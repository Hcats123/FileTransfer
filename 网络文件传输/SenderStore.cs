namespace 网络文件传输;

public class SenderStore
{
    private readonly object _lock = new();
    private readonly Dictionary<string, SenderRecord> _records = new();

    public SenderRecord AddFile(string path)
    {
        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
            throw new ArgumentException($"文件不存在或不是普通文件: {fullPath}");

        var info = new FileInfo(fullPath);

        lock (_lock)
        {
            foreach (var rec in _records.Values)
                if (rec.Path == fullPath) return rec;

            var fileId = Guid.NewGuid().ToString("N");
            var record = new SenderRecord
            {
                FileId = fileId,
                Path = fullPath,
                Name = Path.GetFileName(fullPath),
                Size = info.Length,
                Downloads = 0,
                CreatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0
            };
            _records[fileId] = record;
            return record;
        }
    }

    public bool RemoveFile(string fileId)
    {
        lock (_lock) return _records.Remove(fileId);
    }

    public SenderRecord? Get(string fileId)
    {
        lock (_lock) return _records.TryGetValue(fileId, out var rec) ? rec : null;
    }

    public List<SenderRecord> ListAll()
    {
        lock (_lock) return _records.Values.ToList();
    }

    public void IncrementDownloads(string fileId)
    {
        lock (_lock)
        {
            if (_records.TryGetValue(fileId, out var rec)) rec.Downloads++;
        }
    }
}