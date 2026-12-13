using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using QRCoder;
using System.Collections.ObjectModel;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace 网络文件传输;

public sealed partial class SenderPage : Page
{
    private readonly SenderStore _store = new();
    private readonly ObservableCollection<SenderItem> _items = new();
    private string _shareBaseUrl = "";
    private string _url = "";
    private DispatcherTimer? _refreshTimer;

    // 手动记录选中的 FileId，防止 ListView 焦点丢失导致选中被清空
    private HashSet<string> _selectedIds = new();

    public SenderPage()
    {
        InitializeComponent();

        FileListView.ItemsSource = _items;
        FileListView.SelectionChanged += FileListView_SelectionChanged;
        Loaded += SenderPage_Loaded;
    }
    protected override void OnNavigatedFrom(NavigationEventArgs e)
    {
        base.OnNavigatedFrom(e);
        if (e.NavigationMode == NavigationMode.Back)
        {
            _refreshTimer?.Stop();
            App.SenderHost?.Dispose();
            App.SenderHost = null;
        }
    }

    // 记录用户的选中状态
    private void FileListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selectedIds.Clear();
        foreach (SenderItem item in FileListView.SelectedItems)
        {
            _selectedIds.Add(item.FileId);
        }
    }

    private async void SenderPage_Loaded(object sender, RoutedEventArgs e)
    {
        // 如果已经启动过服务器，直接刷新界面，不再重复启动
        if (App.SenderHost != null)
        {
            RefreshFiles();
            return;
        }

        try
        {
            var ip = Utils.GetLocalIp();
            _url = $"http://{ip}:5000";
            _shareBaseUrl = _url + "/download/";

            var host = ServerHost.Start(port =>
            {
                var a = SenderServer.Build(_store);
                a.Urls.Clear();
                a.Urls.Add($"http://0.0.0.0:{port}");
                return a;
            });
            App.SenderHost = host;
            _url = $"http://{ip}:{host.Port}";
            _shareBaseUrl = _url + "/download/";

            InfoText.Text = $"访问地址：{_url}\n提示：客户端浏览器打开此地址即可下载文件";
            await ShowQrCodeAsync(_url);

            _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _refreshTimer.Tick += (_, _) => RefreshFiles();
            _refreshTimer.Start();

            RefreshFiles();
        }
        catch (Exception ex)
        {
            InfoText.Text = $"启动失败：{ex.Message}";
        }
    }

    private void RefreshFiles()
    {
        var currentRecords = _store.ListAll()
            .OrderByDescending(r => r.CreatedAt)
            .ToList();

        var currentIds = currentRecords.Select(r => r.FileId).ToHashSet();

        // 移除已被删掉的记录
        for (int i = _items.Count - 1; i >= 0; i--)
        {
            if (!currentIds.Contains(_items[i].FileId))
            {
                _items.RemoveAt(i);
            }
        }

        // 增量更新/添加
        for (int i = 0; i < currentRecords.Count; i++)
        {
            var r = currentRecords[i];
            var existing = _items.FirstOrDefault(item => item.FileId == r.FileId);
            if (existing != null)
            {
                existing.DownloadsText = r.Downloads.ToString();
            }
            else
            {
                _items.Insert(i, new SenderItem
                {
                    FileId = r.FileId,
                    Name = r.Name,
                    SizeText = Utils.FormatSize(r.Size),
                    DownloadsText = r.Downloads.ToString(),
                    ShareUrl = _shareBaseUrl + r.FileId,
                    CreatedText = Utils.TimeString(r.CreatedAt),
                    FilePath = r.Path
                });
            }
        }
    }

    private async void AddButton_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add("*");
        var hwnd = WindowNative.GetWindowHandle(App.MainWindow);
        InitializeWithWindow.Initialize(picker, hwnd);

        var files = await picker.PickMultipleFilesAsync();
        if (files == null || files.Count == 0) return;

        foreach (var file in files)
        {
            try { _store.AddFile(file.Path); }
            catch (Exception ex)
            {
                await ShowErrorAsync("添加文件失败", ex.Message);
            }
        }
        RefreshFiles();
    }

    private void RemoveButton_Click(object sender, RoutedEventArgs e)
    {
        // ★ 关键修复 2：优先使用我们手动记录的 _selectedIds
        var idsToRemove = _selectedIds.ToList();

        // 如果因为一些极端原因还是为空，再尝试从 SelectedItem 拿一次
        if (idsToRemove.Count == 0 && FileListView.SelectedItem is SenderItem item)
        {
            idsToRemove.Add(item.FileId);
        }

        if (idsToRemove.Count == 0) return;

        foreach (var id in idsToRemove)
        {
            _store.RemoveFile(id);
        }

        _selectedIds.Clear();
        FileListView.SelectedItems.Clear(); // 清除 UI 选择
        RefreshFiles();
    }

    private void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        var package = new DataPackage();
        package.SetText(_url);
        Clipboard.SetContent(package);
        CopyButton.Content = "√ 已复制网址";
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        t.Tick += (_, _) => { CopyButton.Content = "复制访问地址"; t.Stop(); };
        t.Start();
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
            await ShowErrorAsync("二维码生成失败", ex.Message);
        }
    }

    private async Task ShowErrorAsync(string title, string message)
    {
        var dialog = new ContentDialog
        {
            XamlRoot = this.XamlRoot,
            Title = title,
            Content = message,
            CloseButtonText = "确定"
        };
        await dialog.ShowAsync();
    }
}