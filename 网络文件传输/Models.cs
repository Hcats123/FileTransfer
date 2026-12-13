using System.ComponentModel;

namespace 网络文件传输;

public class SenderRecord
{
    public string FileId { get; init; } = "";
    public string Path { get; init; } = "";
    public string Name { get; init; } = "";
    public long Size { get; init; }
    public int Downloads { get; set; }
    public double CreatedAt { get; init; }
}

public class ReceiverRecord
{
    public string FileId { get; init; } = "";
    public string OriginalName { get; init; } = "";
    public string SafeName { get; init; } = "";
    public long Size { get; set; }
    public long ReceivedSize { get; set; }
    public string ClientIp { get; init; } = "";
    public string Status { get; set; } = "awaiting_approval";
    public string? Error { get; set; }
    public double CreatedAt { get; init; }
    public string FinalPath { get; set; } = "";
    public string DownloadPath { get; set; } = "";
}

public class UploadRequest
{
    public string? Filename { get; set; }
    public long Size { get; set; }
}

/// <summary>发送端 ListView 的显示项。</summary>
public class SenderItem : INotifyPropertyChanged
{
    public string FileId { get; init; } = "";
    public string Name { get; init; } = "";
    public string SizeText { get; init; } = "";
    public string ShareUrl { get; init; } = "";
    public string CreatedText { get; init; } = "";
    public string FilePath { get; init; } = "";

    private string _downloadsText = "";
    public string DownloadsText
    {
        get => _downloadsText;
        set
        {
            _downloadsText = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DownloadsText)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>接收端 ListView 的显示项。</summary>
public class UploadItem : INotifyPropertyChanged
{
    public string FileId { get; init; } = "";
    public string OriginalName { get; init; } = "";
    public string ClientIp { get; init; } = "";
    public string CreatedText { get; init; } = "";
    public string SizeText { get; init; } = "";

    private string _statusText = "";
    public string StatusText
    {
        get => _statusText;
        set { _statusText = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(StatusText))); }
    }

    private bool _isReceiving;
    public bool IsReceiving
    {
        get => _isReceiving;
        set
        {
            _isReceiving = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsReceiving)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(NotReceiving)));
        }
    }

    public bool NotReceiving => !IsReceiving;

    private double _progressValue;
    public double ProgressValue
    {
        get => _progressValue;
        set { _progressValue = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(ProgressValue))); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}