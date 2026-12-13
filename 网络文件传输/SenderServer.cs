using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace 网络文件传输;

public static class SenderServer
{
    public static WebApplication Build(SenderStore store)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = Array.Empty<string>(),
            ContentRootPath = AppContext.BaseDirectory
        });
        builder.Logging.ClearProviders();
        var app = builder.Build();

        app.MapGet("/", () => Results.Content(SenderHtml.Index, "text/html; charset=utf-8"));

        app.MapGet("/api/files", () =>
        {
            // ★ 移除 .Where(r => File.Exists(r.Path)) 
            // 防止 Kestrel 后台线程因无法识别特殊盘符（如 A:、网络映射盘）而误判文件不存在
            var files = store.ListAll()
                .OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase)
                .Select(r => new
                {
                    file_id = r.FileId,
                    name = r.Name,
                    size = r.Size,
                    downloads = r.Downloads
                })
                .ToList();
            return Results.Json(new { files });
        });

        app.MapGet("/download/{fileId}", (string fileId) =>
        {
            var rec = store.Get(fileId);
            if (rec == null) return Results.NotFound();

            // 如果文件真的不存在，这里会抛出异常，但不会影响列表展示
            store.IncrementDownloads(fileId);
            return Results.File(rec.Path, "application/octet-stream", rec.Name, enableRangeProcessing: true);
        });

        return app;
    }
}