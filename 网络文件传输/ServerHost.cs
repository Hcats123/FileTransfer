using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;

namespace 网络文件传输;

public sealed class ServerHost : IDisposable
{
    private WebApplication? _app;
    public int Port { get; private set; }

    private ServerHost(WebApplication app, int port) { _app = app; Port = port; }

    public static ServerHost Start(
        Func<int, WebApplication> appFactory,
        int preferredPort = 5000,
        int maxTries = 11)
    {
        for (int i = 0; i < maxTries; i++)
        {
            int candidate = preferredPort + i;
            WebApplication app = appFactory(candidate);
            try
            {
                // 启动时稍微等待一下，确保端口占用错误能立刻抛出来
                app.StartAsync().GetAwaiter().GetResult();
                return new ServerHost(app, candidate);
            }
            catch (IOException)
            {
                try { app.DisposeAsync().AsTask().Wait(TimeSpan.FromMilliseconds(500)); } catch { }
            }
        }
        throw new InvalidOperationException(
            $"端口 {preferredPort}-{preferredPort + maxTries - 1} 均被占用");
    }

    public void Dispose()
    {
        var app = _app;
        _app = null;
        if (app == null) return;

        // 直接在后台丢弃，让操作系统随进程结束一并回收。
        _ = Task.Run(async () =>
        {
            try { await app.StopAsync(TimeSpan.FromMilliseconds(200)); } catch { }
            try { await app.DisposeAsync(); } catch { }
        });
    }
}