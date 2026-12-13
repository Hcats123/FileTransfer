using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using Microsoft.Net.Http.Headers;
using System.Net.Http.Json;

namespace 网络文件传输;

public static class ReceiverServer
{
    public static WebApplication Build(ReceiverStore store, Action<string, string> onError)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = Array.Empty<string>(),
            ContentRootPath = AppContext.BaseDirectory
        });
        builder.Logging.ClearProviders();

        builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = null);

        var app = builder.Build();

        app.MapGet("/", () => Results.Content(ReceiverHtml.Index, "text/html; charset=utf-8"));

        app.MapPost("/request-upload", async (HttpRequest req) =>
        {
            UploadRequest? data;
            try { data = await req.ReadFromJsonAsync<UploadRequest>(); }
            catch { return Results.Json(new { error = "请求格式不正确" }, statusCode: 400); }

            if (data == null || string.IsNullOrWhiteSpace(data.Filename) || data.Size < 0)
                return Results.Json(new { error = "参数无效" }, statusCode: 400);

            var (ok, free, pending) = store.CheckDiskSpace(data.Size);
            if (!ok)
            {
                long reserve = Math.Max(100 * 1024 * 1024, (long)(free * 0.1));
                long available = Math.Max(0, free - pending - reserve);
                return Results.Json(new
                {
                    error = $"接收端磁盘空间不足：需要 {Utils.FormatSize(data.Size)}，可用约 {Utils.FormatSize(available)}"
                }, statusCode: 507);
            }

            var rec = store.AddUploadRequest(data.Filename, req.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "", data.Size);
            return Results.Json(new { file_id = rec.FileId, status = rec.Status });
        });

        app.MapGet("/request-upload/{fileId}", (string fileId) =>
        {
            var rec = store.Get(fileId);
            if (rec == null) return Results.NotFound();
            return Results.Json(new { status = rec.Status, error = rec.Error });
        });

        app.MapPost("/upload/{fileId}", async (string fileId, HttpRequest req) =>
        {
            var rec = store.StartUpload(fileId);
            if (rec == null)
                return Results.Json(new { error = "接收端尚未批准接收此文件" }, statusCode: 403);

            var path = rec.DownloadPath;
            try
            {
                if (!req.HasFormContentType)
                    throw new InvalidOperationException("请求不是 multipart 格式");

                if (!MediaTypeHeaderValue.TryParse(req.ContentType, out var mediaType))
                    throw new InvalidOperationException("无法解析 Content-Type");

                var boundary = HeaderUtilities.RemoveQuotes(mediaType.Boundary).Value;
                if (string.IsNullOrEmpty(boundary))
                    throw new InvalidOperationException("无法解析 multipart 边界");

                var reader = new MultipartReader(boundary, req.Body);
                MultipartSection? section;
                bool gotFile = false;
                long step = rec.Size > 0 ? Math.Max(64 * 1024, rec.Size / 1000) : 64 * 1024;

                while ((section = await reader.ReadNextSectionAsync()) != null)
                {
                    if (!ContentDispositionHeaderValue.TryParse(section.ContentDisposition, out var cd))
                        continue;

                    if (!cd.DispositionType.Equals("form-data", StringComparison.OrdinalIgnoreCase))
                        continue;

                    var sectionName = HeaderUtilities.RemoveQuotes(cd.Name).Value;
                    if (sectionName != "file")
                        continue;

                    // ★ 关键修改：使用明确的 using 块限制流的作用域，确保读取完后立刻关闭并落盘
                    using (var dst = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
                    {
                        var buffer = new byte[81920];
                        long total = 0;
                        long lastReport = 0;
                        int read;

                        while ((read = await section.Body.ReadAsync(buffer, 0, buffer.Length)) > 0)
                        {
                            if (rec.Size > 0 && total + read > rec.Size)
                            {
                                var err = $"文件超出声明大小（已收 {total + read} / 声明 {rec.Size} 字节）";
                                store.FailUpload(fileId, err);
                                throw new InvalidOperationException(err);
                            }

                            await dst.WriteAsync(buffer.AsMemory(0, read));
                            total += read;

                            if (total - lastReport >= step || total >= rec.Size)
                            {
                                store.UpdateUploadProgress(fileId, total);
                                lastReport = total;
                            }
                        }
                        await dst.FlushAsync(); // ★ 强制刷新缓冲区落盘
                    }

                    // 此时 dst 已经 Dispose，数据全部落盘，再去取文件大小就绝对准确了
                    long actualSize = new FileInfo(path).Length;

                    if (rec.Size > 0 && actualSize != rec.Size)
                        throw new InvalidOperationException($"文件大小不符：预期 {rec.Size} 字节，实际 {actualSize} 字节");

                    var (ok, result) = store.FinishUpload(fileId, actualSize);
                    if (!ok) throw new IOException(result);
                    gotFile = true;
                    break;
                }

                if (!gotFile)
                    throw new InvalidOperationException("没有收到文件");

                return Results.Json(new { file_id = fileId, status = "confirmed" });
            }
            catch (Exception ex)
            {
                store.FailUpload(fileId);
                try { if (File.Exists(path)) File.Delete(path); } catch { }
                onError("上传失败", $"文件“{rec.OriginalName}”上传失败：{ex.Message}");
                return Results.Json(new { error = $"保存失败：{ex.Message}" }, statusCode: 500);
            }
        });

        return app;
    }
}