using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using QRCoder;
using System.Collections.ObjectModel;
using System.Diagnostics;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.AccessCache;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace 网络文件传输;

public sealed partial class ReceiverPage : Page
{
    private ReceiverStore _store = null!;
    private readonly ObservableCollection<UploadItem> _items = new();
    private string _url = "";
    private string _lastSig = "";
    private DispatcherTimer? _refreshTimer;
    private readonly DispatcherQueue _dispatcher;

    // 用于标识 FutureAccessList 中的目录
    private const string DownloadFolderToken = "NetworkFileTransferDownloadFolder";

    public ReceiverPage()
    {
        InitializeComponent();

        _dispatcher = DispatcherQueue.GetForCurrentThread();
        UploadListView.ItemsSource = _items;
        Loaded += ReceiverPage_Loaded;
    }
    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        if (e.NavigationMode == NavigationMode.Back)
        {
            _refreshTimer?.Stop();
            App.ReceiverHost?.Dispose();
            App.ReceiverHost = null;
        }
    }

    private async void ReceiverPage_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            // 初始化保存目录（优先从 FutureAccessList 恢复，MSIX 模式下必须）
            var initialDownloadDir = await GetOrPickDownloadFolderAsync();
            if (initialDownloadDir == null) return; // 用户取消了选择

            _store = new ReceiverStore(initialDownloadDir.Path);

            var ip = Utils.GetLocalIp();
            _url = $"http://{ip}:5000";

            // 启动服务器
            var host = ServerHost.Start(port =>
            {
                var a = ReceiverServer.Build(_store, OnServerError);
                a.Urls.Clear();
                a.Urls.Add($"http://0.0.0.0:{port}");
                return a;
            });
            App.ReceiverHost = host;
            _url = $"http://{ip}:{host.Port}";

            InfoText.Text = $"访问地址：{_url}\n保存目录：{_store.ConfirmedDir}";
            await ShowQrCodeAsync(_url);

            // 启动 UI 刷新定时器
            _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
            _refreshTimer.Tick += (_, _) => OnTick();
            _refreshTimer.Start();
        }
        catch (Exception ex)
        {
            InfoText.Text = $"启动失败：{ex.Message}";
        }
    }

    /// <summary>
    /// 获取或请求用户选择保存目录 (MSIX 授权逻辑)
    /// </summary>
    private async Task<StorageFolder?> GetOrPickDownloadFolderAsync()
    {
        if (StorageApplicationPermissions.FutureAccessList.ContainsItem(DownloadFolderToken))
        {
            try
            {
                return await StorageApplicationPermissions.FutureAccessList.GetFolderAsync(DownloadFolderToken);
            }
            catch
            {
                // 令牌失效，继续走选择流程
            }
        }

        var picker = new FolderPicker();
        picker.FileTypeFilter.Add("*");

        var hwnd = WindowNative.GetWindowHandle(App.MainWindow);
        InitializeWithWindow.Initialize(picker, hwnd);

        var folder = await picker.PickSingleFolderAsync();
        if (folder != null)
        {
            StorageApplicationPermissions.FutureAccessList.AddOrReplace(DownloadFolderToken, folder);
        }
        return folder;
    }

    private void OnTick()
    {
        RefreshRecords();

        // 取出待确认的上传请求并弹窗
        foreach (var req in _store.TakeUploadRequests())
        {
            _ = ShowUploadConfirmDialogAsync(req);
        }
    }

    private void RefreshRecords()
    {
        var recs = _store.ListAll()
            .OrderByDescending(r => r.Status is "awaiting_approval" or "prompting" or "approved" or "receiving")
            .ThenByDescending(r => r.CreatedAt)
            .Take(200)
            .ToList();

        var sig = string.Join("|", recs.Select(r => $"{r.FileId}:{r.Status}:{r.ReceivedSize}"));
        if (sig == _lastSig) return;
        _lastSig = sig;

        var byId = _items.ToDictionary(i => i.FileId);
        var newItems = new List<UploadItem>();

        foreach (var r in recs)
        {
            if (byId.TryGetValue(r.FileId, out var existing))
            {
                existing.StatusText = MapStatus(r.Status);
                existing.IsReceiving = r.Status == "receiving";
                existing.ProgressValue = r.Size > 0 ? (double)r.ReceivedSize * 1000 / r.Size : 0;
                newItems.Add(existing);
            }
            else
            {
                newItems.Add(new UploadItem
                {
                    FileId = r.FileId,
                    OriginalName = r.OriginalName,
                    ClientIp = r.ClientIp,
                    CreatedText = Utils.TimeString(r.CreatedAt),
                    SizeText = Utils.FormatSize(r.Size),
                    StatusText = MapStatus(r.Status),
                    IsReceiving = r.Status == "receiving",
                    ProgressValue = r.Size > 0 ? (double)r.ReceivedSize * 1000 / r.Size : 0
                });
            }
        }

        for (int i = _items.Count - 1; i >= 0; i--)
            if (!newItems.Any(n => n.FileId == _items[i].FileId))
                _items.RemoveAt(i);

        for (int i = 0; i < newItems.Count; i++)
        {
            var target = newItems[i];
            if (i < _items.Count && _items[i].FileId == target.FileId) continue;
            int existingIndex = -1;
            for (int j = i; j < _items.Count; j++)
                if (_items[j].FileId == target.FileId) { existingIndex = j; break; }
            if (existingIndex >= 0) _items.Move(existingIndex, i);
            else _items.Insert(i, target);
        }
    }

    private async Task ShowUploadConfirmDialogAsync(ReceiverRecord rec)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = this.XamlRoot,
            Title = "确认接收文件",
            Content = $"客户端 {rec.ClientIp} 请求上传文件：\n" +
                      $"{rec.OriginalName}\n大小：{Utils.FormatSize(rec.Size)}\n\n",
            PrimaryButtonText = "接收",
            CloseButtonText = "拒绝",
            DefaultButton = ContentDialogButton.Close
        };

        var result = await dialog.ShowAsync();
        _store.DecideUpload(rec.FileId, result == ContentDialogResult.Primary);
    }

    private void OnServerError(string title, string message)
    {
        _dispatcher.TryEnqueue(async () =>
        {
            var dialog = new ContentDialog
            {
                XamlRoot = this.XamlRoot,
                Title = title,
                Content = message,
                CloseButtonText = "确定"
            };
            try { await dialog.ShowAsync(); } catch { }
        });
    }

    private async void ChangeDirButton_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FolderPicker();
        picker.FileTypeFilter.Add("*");
        var hwnd = WindowNative.GetWindowHandle(App.MainWindow);
        InitializeWithWindow.Initialize(picker, hwnd);

        var folder = await picker.PickSingleFolderAsync();
        if (folder == null) return;

        StorageApplicationPermissions.FutureAccessList.AddOrReplace(DownloadFolderToken, folder);

        _store.SetDownloadDir(folder.Path);
        InfoText.Text = $"访问地址：{_url}\n保存目录：{_store.ConfirmedDir}";
    }

    private void OpenDirButton_Click(object sender, RoutedEventArgs e)
    {
        Process.Start(new ProcessStartInfo
        {
            FileName = _store.ConfirmedDir,
            UseShellExecute = true
        });
    }

    private void CopyUrlButton_Click(object sender, RoutedEventArgs e)
    {
        var package = new DataPackage();
        package.SetText(_url);
        Clipboard.SetContent(package);
    }

    private async Task ShowQrCodeAsync(string url)
    {
        try
        {
            using var generator = new QRCodeGenerator();
            using var data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
            var pngBytes = new PngByteQRCode(data).GetGraphic(10);

            using var ms = new MemoryStream(pngBytes);
            var image = new BitmapImage();
            using var ras = ms.AsRandomAccessStream();
            await image.SetSourceAsync(ras);
            QrImage.Source = image;
        }
        catch (Exception ex)
        {
            await new ContentDialog
            {
                XamlRoot = this.XamlRoot,
                Title = "二维码生成失败",
                Content = ex.Message,
                CloseButtonText = "确定"
            }.ShowAsync();
        }
    }

    private static string MapStatus(string s) => s switch
    {
        "awaiting_approval" or "prompting" => "等待确认",
        "approved" => "等待客户端上传",
        "confirmed" => "已保存",
        "rejected" => "已拒绝",
        "failed" => "上传失败",
        _ => s
    };
}