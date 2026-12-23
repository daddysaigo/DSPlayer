using System.IO;
using System.Text;
using System.Threading.Channels;

namespace DSPlayer.Services;

/// <summary>
/// player.log writer. Callers only queue; a background task appends whatever has
/// piled up in one go, so neither the UI nor the mpv event thread waits on disk.
/// </summary>
public sealed class PlayerLog : IDisposable
{
    public const long DefaultMaxBytes = 5 * 1024 * 1024;

    private readonly string _path;
    private readonly long _maxBytes;
    private readonly Channel<string> _queue = Channel.CreateUnbounded<string>(
        new UnboundedChannelOptions { SingleReader = true });
    private readonly Task _writer;

    public PlayerLog(string path, long maxBytes = DefaultMaxBytes)
    {
        _path = path;
        _maxBytes = maxBytes;
        _writer = Task.Run(WriteLoopAsync);
    }

    public void Write(string message) =>
        _queue.Writer.TryWrite(
            DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + message + Environment.NewLine);

    /// <summary>Flush what is queued. Later writes are dropped.</summary>
    public void Dispose()
    {
        _queue.Writer.TryComplete();
        try { _writer.Wait(TimeSpan.FromSeconds(2)); } catch { /* ignore */ }
    }

    private async Task WriteLoopAsync()
    {
        try
        {
            var dir = Path.GetDirectoryName(_path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            // One old generation is kept as player.log.old.
            if (new FileInfo(_path) is { Exists: true } log && log.Length > _maxBytes)
                File.Move(_path, _path + ".old", overwrite: true);
        }
        catch { /* another player may hold the file; try again next launch */ }

        var batch = new StringBuilder();
        while (await _queue.Reader.WaitToReadAsync().ConfigureAwait(false))
        {
            batch.Clear();
            while (_queue.Reader.TryRead(out var line))
                batch.Append(line);
            await AppendAsync(batch.ToString()).ConfigureAwait(false);
        }
    }

    private async Task AppendAsync(string text)
    {
        // Several players share this file, so a collision is normal. Retry instead of losing lines.
        for (var attempt = 1; attempt <= 10; attempt++)
        {
            try
            {
                File.AppendAllText(_path, text);
                return;
            }
            catch (IOException)
            {
                await Task.Delay(5 * attempt).ConfigureAwait(false);
            }
            catch
            {
                return;
            }
        }
    }
}

/// <summary>
/// Limits messages that differ only in their numbers. mpv repeats some warnings for every
/// video frame, which once made up two thirds of a 28 MB log. Not thread-safe.
/// </summary>
public sealed class LogThrottle
{
    public const int MaxPerWindow = 3;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    private readonly Dictionary<string, (DateTime Start, int Count)> _seen = new(StringComparer.Ordinal);

    /// <summary>Text to log, or null when this kind of message has used up its window.</summary>
    public string? Filter(string message, DateTime utcNow)
    {
        var key = string.Concat(message.Where(c => !char.IsAsciiDigit(c)));
        if (!_seen.TryGetValue(key, out var s) || utcNow - s.Start >= Window)
        {
            if (_seen.Count >= 256) _seen.Clear();
            _seen[key] = (utcNow, 1);
            var skipped = s.Count - MaxPerWindow;
            return skipped > 0 ? message + " (+" + skipped + " similar skipped)" : message;
        }

        _seen[key] = (s.Start, s.Count + 1);
        return s.Count < MaxPerWindow ? message : null;
    }
}
