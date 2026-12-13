using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace 网络文件传输;

public sealed partial class MainPage : Page
{
    public MainPage()
    {
        InitializeComponent();
    }

    private void SendButton_Click(object sender, RoutedEventArgs e)
        => Frame.Navigate(typeof(SenderPage));

    private void ReceiveButton_Click(object sender, RoutedEventArgs e)
        => Frame.Navigate(typeof(ReceiverPage));
}