using Microsoft.UI.Xaml;

namespace 网络文件传输
{
    public partial class App : Application
    {
        // 供 FileOpenPicker / FolderPicker 的 InitializeWithWindow 使用
        public static Window? MainWindow { get; private set; }

        // 供窗口关闭时同步释放 Kestrel
        public static ServerHost? SenderHost { get; set; }
        public static ServerHost? ReceiverHost { get; set; }

        public App()
        {
            InitializeComponent();
        }

        protected override void OnLaunched(LaunchActivatedEventArgs args)
        {
            MainWindow = new MainWindow();
            MainWindow.Activate();
        }

        /// <summary>窗口关闭时统一停止两个服务器。</summary>
        public static void ShutdownServers()
        {
            try { SenderHost?.Dispose(); } catch { }
            try { ReceiverHost?.Dispose(); } catch { }
            SenderHost = null;
            ReceiverHost = null;
        }
    }
}