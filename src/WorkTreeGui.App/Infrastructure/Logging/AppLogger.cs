using System.Collections.Concurrent;
using System.IO;
using System.Text;

namespace WorkTreeGui.App.Infrastructure.Logging;

public sealed class AppLogger
{
    private readonly string _logFilePath;
    private readonly BlockingCollection<string> _queue = new(boundedCapacity: 2000);
    private readonly CancellationTokenSource _cts = new();

    public event Action<string>? LineWritten;

    public AppLogger(string logFilePath)
    {
        _logFilePath = logFilePath;
        Directory.CreateDirectory(Path.GetDirectoryName(_logFilePath)!);
        _ = Task.Run(WriterLoop);
    }

    public void Log(LogLevel level, string message)
    {
        var line = FormatLine(level, message);
        TryEnqueue(line);
    }

    public void Log(LogLevel level, Exception ex, string? message = null)
    {
        var payload = message is null ? ex.ToString() : (message + "\n" + ex);
        var line = FormatLine(level, payload);
        TryEnqueue(line);
    }

    public void Dispose()
    {
        _cts.Cancel();
        _queue.CompleteAdding();
    }

    private void TryEnqueue(string line)
    {
        try
        {
            if (!_queue.TryAdd(line))
            {
                // 丢弃最旧的一条，避免卡死
                _queue.TryTake(out _);
                _queue.TryAdd(line);
            }
        }
        catch
        {
            // ignore
        }

        try
        {
            LineWritten?.Invoke(line);
        }
        catch
        {
            // ignore
        }
    }

    private async Task WriterLoop()
    {
        try
        {
            await using var stream = new FileStream(_logFilePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
            await using var writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };

            while (!_cts.IsCancellationRequested)
            {
                string? line;
                try
                {
                    line = _queue.Take(_cts.Token);
                }
                catch
                {
                    break;
                }

                await writer.WriteLineAsync(line);
            }
        }
        catch
        {
            // ignore
        }
    }

    private static string FormatLine(LogLevel level, string message)
    {
        var lvl = level.ToString().ToUpperInvariant();
        var msg = message.Replace("\r\n", "\n").TrimEnd();
        msg = msg.Replace("\n", "\\n");
        return $"[{DateTime.Now:O}] {lvl} {msg}";
    }
}

