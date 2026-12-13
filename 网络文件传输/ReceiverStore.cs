using System.Text;
using System.Text.RegularExpressions;

namespace 网络文件传输;

public class ReceiverStore
{
    private readonly object _lock = new();
    private readonly Dictionary<string, ReceiverRecord> _records = new();
    private const int MaxRecords = 1000;

    public string DownloadDir { get; private set; } = "";
    public string ConfirmedDir { get; private set; } = "";

    public ReceiverStore(string downloadDir) => SetDownloadDir(downloadDir);

    public void SetDownloadDir(string downloadDir)
    {
        var confirmed = Path.Combine(downloadDir, "网络文件传输");
        Directory.CreateDirectory(confirmed);
        lock (_lock)
        {
            DownloadDir = downloadDir;
            ConfirmedDir = confirmed;
        }
    }

    public (bool ok, long free, long pending) CheckDiskSpace(long extraNeeded)
    {
        long free;
        try
        {
            var drive = new DriveInfo(Path.GetPathRoot(ConfirmedDir)!);
            free = drive.AvailableFreeSpace;
        }
        catch { return (true, 0, 0); }

        long pending = 0;
        lock (_lock)
        {
            foreach (var r in _records.Values)
            {
                if (r.Status == "receiving") pending += Math.Max(0, r.Size - r.ReceivedSize);
                else if (r.Status is "awaiting_approval" or "prompting" or "approved") pending += r.Size;
            }
        }

        long reserve = Math.Max(100 * 1024 * 1024, (long)(free * 0.1));
        long usable = free - reserve;
        return extraNeeded + pending > usable ? (false, free, pending) : (true, free, pending);
    }

    public ReceiverRecord AddUploadRequest(string originalName, string clientIp, long size)
    {
        var fileId = Guid.NewGuid().ToString("N");
        var safeName = SanitizeFilename(originalName, fileId);

        lock (_lock)
        {
            var rec = new ReceiverRecord
            {
                FileId = fileId,
                OriginalName = originalName,
                SafeName = safeName,
                Size = size,
                ClientIp = clientIp,
                Status = "awaiting_approval",
                CreatedAt = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0
            };
            _records[fileId] = rec;
            CleanupLocked();
            return rec;
        }
    }

    public List<ReceiverRecord> TakeUploadRequests()
    {
        lock (_lock)
        {
            var list = new List<ReceiverRecord>();
            foreach (var rec in _records.Values)
            {
                if (rec.Status == "awaiting_approval")
                {
                    rec.Status = "prompting";
                    list.Add(rec);
                }
            }
            return list;
        }
    }

    public bool DecideUpload(string fileId, bool approved)
    {
        lock (_lock)
        {
            if (!_records.TryGetValue(fileId, out var rec) || rec.Status != "prompting") return false;
            rec.Status = approved ? "approved" : "rejected";
            return true;
        }
    }

    public ReceiverRecord? StartUpload(string fileId)
    {
        lock (_lock)
        {
            if (!_records.TryGetValue(fileId, out var rec) || rec.Status != "approved") return null;
            var (finalPath, downloadPath) = ReserveDownloadTargetLocked(ConfirmedDir, rec.SafeName);
            rec.Status = "receiving";
            rec.FinalPath = finalPath;
            rec.DownloadPath = downloadPath;
            return rec;
        }
    }

    public (bool ok, string result) FinishUpload(string fileId, long size)
    {
        lock (_lock)
        {
            if (!_records.TryGetValue(fileId, out var rec) || rec.Status != "receiving")
                return (false, "状态不正确");
            if (!File.Exists(rec.DownloadPath)) return (false, "文件不存在");

            var dst = rec.FinalPath;
            if (File.Exists(dst))
            {
                var (newDst, newDownload) = ReserveDownloadTargetLocked(ConfirmedDir, rec.SafeName);
                try { File.Delete(newDownload); } catch { }
                dst = newDst;
            }

            try { File.Move(rec.DownloadPath, dst, overwrite: false); }
            catch (IOException ex) { return (false, ex.Message); }

            rec.Size = size;
            rec.ReceivedSize = size;
            rec.Status = "confirmed";
            rec.FinalPath = dst;
            return (true, dst);
        }
    }

    public void UpdateUploadProgress(string fileId, long received)
    {
        lock (_lock)
        {
            if (_records.TryGetValue(fileId, out var rec) && rec.Status == "receiving")
                rec.ReceivedSize = received;
        }
    }

    public void FailUpload(string fileId, string? error = null)
    {
        lock (_lock)
        {
            if (_records.TryGetValue(fileId, out var rec) && rec.Status is "receiving" or "approved")
            {
                rec.Status = "failed";
                if (error != null) rec.Error = error;
            }
        }
    }

    public ReceiverRecord? Get(string fileId)
    {
        lock (_lock) return _records.TryGetValue(fileId, out var rec) ? rec : null;
    }

    public List<ReceiverRecord> ListAll()
    {
        lock (_lock) return _records.Values.ToList();
    }

    private void CleanupLocked()
    {
        if (_records.Count <= MaxRecords) return;
        var done = _records
            .Where(kv => kv.Value.Status is "confirmed" or "rejected" or "failed")
            .OrderBy(kv => kv.Value.CreatedAt)
            .ToList();
        int overflow = _records.Count - MaxRecords;
        for (int i = 0; i < overflow && i < done.Count; i++)
            _records.Remove(done[i].Key);
    }

    private static (string finalPath, string downloadPath) ReserveDownloadTargetLocked(string folder, string name)
    {
        var stem = Path.GetFileNameWithoutExtension(name);
        var ext = Path.GetExtension(name);
        int i = 0;
        while (true)
        {
            var finalName = i == 0 ? name : $"{stem}_{i}{ext}";
            var finalPath = Path.Combine(folder, finalName);
            var downloadPath = Path.Combine(folder, finalName + ".download");
            if (File.Exists(finalPath)) { i++; continue; }
            try
            {
                using var _ = new FileStream(downloadPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                return (finalPath, downloadPath);
            }
            catch (IOException) { i++; }
        }
    }

    private static readonly Regex InvalidChars = new(@"[\x00-\x1f<>:""|?*\\/]", RegexOptions.Compiled);

    public static string SanitizeFilename(string name, string fallback = "unnamed")
    {
        if (string.IsNullOrEmpty(name)) return fallback;
        name = name.Replace('\\', '/');
        int idx = name.LastIndexOf('/');
        if (idx >= 0) name = name[(idx + 1)..];
        name = InvalidChars.Replace(name, "_").Trim().Trim('.');
        if (string.IsNullOrEmpty(name) || name is "." or "..") name = fallback;
        while (Encoding.UTF8.GetByteCount(name) > 200)
        {
            var stem = Path.GetFileNameWithoutExtension(name);
            var ext = Path.GetExtension(name);
            if (string.IsNullOrEmpty(stem)) break;
            name = stem[..^1] + ext;
        }
        return name;
    }
}