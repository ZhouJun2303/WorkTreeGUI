using System.Diagnostics;
using System.Text;

namespace WorkTreeGui.Git.Process;

public sealed class CommandRunner
{
    public async Task<CommandResult> RunAsync(
        string fileName,
        IReadOnlyList<string> args,
        string? workingDirectory,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };

        if (!string.IsNullOrWhiteSpace(workingDirectory))
        {
            startInfo.WorkingDirectory = workingDirectory!;
        }

        foreach (var a in args)
        {
            startInfo.ArgumentList.Add(a);
        }

        using var process = new System.Diagnostics.Process { StartInfo = startInfo, EnableRaisingEvents = true };

        try
        {
            if (!process.Start())
            {
                throw new CommandException($"启动进程失败：{fileName}");
            }
        }
        catch (Exception ex) when (ex is not CommandException)
        {
            throw new CommandException($"启动进程失败：{fileName}", ex);
        }

        var stdoutTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderrTask = process.StandardError.ReadToEndAsync(cancellationToken);

        try
        {
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            TryKill(process);
            throw;
        }

        var stdout = await stdoutTask;
        var stderr = await stderrTask;

        return new CommandResult(process.ExitCode, Normalize(stdout), Normalize(stderr));
    }

    private static void TryKill(System.Diagnostics.Process p)
    {
        try
        {
            if (!p.HasExited)
            {
                p.Kill(entireProcessTree: true);
            }
        }
        catch
        {
            // best effort
        }
    }

    private static string Normalize(string s)
    {
        // git 输出可能包含 \r\n，统一为 \n 便于解析/测试
        return s.Replace("\r\n", "\n");
    }
}

