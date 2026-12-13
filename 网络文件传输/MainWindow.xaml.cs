using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Navigation;

namespace 网络文件传输;

public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.SetIcon("Assets/AppIcon.ico");

        RootFrame.Navigated += RootFrame_Navigated;
        RootFrame.Navigate(typeof(MainPage));

        Closed += (_, _) => App.ShutdownServers();
    }

    private void RootFrame_Navigated(object sender, NavigationEventArgs e)
    {
        // 主页隐藏返回按钮；发送/接收页显示返回按钮
        AppTitleBar.IsBackButtonVisible = e.SourcePageType != typeof(MainPage);
    }

    private void AppTitleBar_BackRequested(Microsoft.UI.Xaml.Controls.TitleBar sender, object args)
    {
        if (RootFrame.CanGoBack)
        {
            RootFrame.GoBack();
        }
    }
}