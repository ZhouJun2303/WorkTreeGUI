using System.Text;
using WorkTreeGui.Core.Models;
using WorkTreeGui.Core.Services;
using WorkTreeGui.Git.Parsing;
using WorkTreeGui.Git.Process;

namespace WorkTreeGui.Git.Services;

public sealed class GitService : IGitService
{
    private readonly CommandRunner _runner = new();

    public async Task<string> GetGitVersionAsync(CancellationToken cancellationToken = default)
    {
        var r = await _runner.RunAsync("git", new[] { "--version" }, workingDirectory: null, cancellationToken);
        EnsureOk(r, "git --version");
        return r.StdOut.Trim();
    }

    public async Task<IReadOnlyList<WorktreeInfo>> ListWorktreesAsync(string repositoryPath, CancellationToken cancellationToken = default)
    {
        var r = await _runner.RunAsync(
            "git",
            new[] { "-C", repositoryPath, "worktree", "list", "--porcelain" },
            workingDirectory: null,
            cancellationToken);
        EnsureOk(r, "git worktree list --porcelain");
        return WorktreeListPorcelainParser.Parse(r.StdOut);
    }

    public async Task AddWorktreeAsync(
        string repositoryPath,
        string worktreePath,
        string? branchName,
        string? startPoint,
        bool detach,
        CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "-C", repositoryPath, "worktree", "add" };

        if (detach)
        {
            args.Add("--detach");
        }

        if (!string.IsNullOrWhiteSpace(branchName))
        {
            // 兼容两种：已有分支 / 新分支。这里采用 -b + startPoint 的形式创建新分支；
            // 如果 startPoint 为空，则依赖 git 默认（通常是 HEAD）。
            args.Add("-b");
            args.Add(branchName!);
        }

        args.Add(worktreePath);

        if (!string.IsNullOrWhiteSpace(startPoint))
        {
            args.Add(startPoint!);
        }
        else if (string.IsNullOrWhiteSpace(branchName) && detach)
        {
            // detach 模式下如果没指定 startPoint，保持 git 默认（HEAD）
        }

        var r = await _runner.RunAsync("git", args, workingDirectory: null, cancellationToken);
        EnsureOk(r, "git worktree add");
    }

    public async Task RemoveWorktreeAsync(string repositoryPath, string worktreePath, bool force, CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "-C", repositoryPath, "worktree", "remove" };
        if (force) args.Add("--force");
        args.Add(worktreePath);

        var r = await _runner.RunAsync("git", args, workingDirectory: null, cancellationToken);
        EnsureOk(r, "git worktree remove");
    }

    public async Task PruneWorktreesAsync(string repositoryPath, CancellationToken cancellationToken = default)
    {
        var r = await _runner.RunAsync("git", new[] { "-C", repositoryPath, "worktree", "prune" }, workingDirectory: null, cancellationToken);
        EnsureOk(r, "git worktree prune");
    }

    public async Task<IReadOnlyList<string>> ListRecentLocalBranchesAsync(string repositoryPath, int limit = 10, CancellationToken cancellationToken = default)
    {
        // 按最后一次提交时间排序，取最近更新的本地分支
        var args = new List<string>
        {
            "-C", repositoryPath,
            "for-each-ref",
            $"--count={Math.Max(1, limit)}",
            "--sort=-committerdate",
            "--format=%(refname:short)",
            "refs/heads"
        };

        var r = await _runner.RunAsync("git", args, workingDirectory: null, cancellationToken);
        EnsureOk(r, "git for-each-ref");

        var lines = r.StdOut
            .Replace("\r\n", "\n")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return lines.Where(l => !string.IsNullOrWhiteSpace(l)).Take(limit).ToList();
    }

    public async Task<IReadOnlyList<string>> ListRecentOriginBranchesAsync(string repositoryPath, int limit = 10, CancellationToken cancellationToken = default)
    {
        // 取 origin 的远端跟踪分支（排除 origin/HEAD），按最近提交时间排序
        var args = new List<string>
        {
            "-C", repositoryPath,
            "for-each-ref",
            $"--count={Math.Max(1, limit + 1)}",
            "--sort=-committerdate",
            "--format=%(refname:short)",
            "refs/remotes/origin"
        };

        var r = await _runner.RunAsync("git", args, workingDirectory: null, cancellationToken);
        EnsureOk(r, "git for-each-ref (origin)");

        var lines = r.StdOut
            .Replace("\r\n", "\n")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(x => !string.Equals(x, "origin/HEAD", StringComparison.OrdinalIgnoreCase))
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Take(limit)
            .ToList();

        return lines;
    }

    public async Task<IReadOnlyList<CommitInfo>> ListRecentCommitsAsync(string repositoryPath, int limit = 10, CancellationToken cancellationToken = default)
    {
        // 起点可用提交 SHA，这里返回短 SHA + 作者 + 主题（更适合下拉展示）
        var args = new List<string>
        {
            "-C", repositoryPath,
            "log",
            $"--max-count={Math.Max(1, limit)}",
            "--pretty=format:%h%x09%an%x09%s",
            "HEAD",
        };

        var r = await _runner.RunAsync("git", args, workingDirectory: null, cancellationToken);
        EnsureOk(r, "git log");

        var lines = r.StdOut
            .Replace("\r\n", "\n")
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

        var list = new List<CommitInfo>();
        foreach (var line in lines)
        {
            // sha \t author \t subject
            var parts = line.Split('\t');
            if (parts.Length < 3) continue;
            var sha = parts[0].Trim();
            var author = parts[1].Trim();
            var subject = string.Join('\t', parts.Skip(2)).Trim();
            if (string.IsNullOrWhiteSpace(sha)) continue;
            list.Add(new CommitInfo(sha, author, subject));
            if (list.Count >= limit) break;
        }
        return list;
    }

    public async Task DeleteLocalBranchAsync(string repositoryPath, string branchName, bool force, CancellationToken cancellationToken = default)
    {
        var args = new List<string> { "-C", repositoryPath, "branch" };
        args.Add(force ? "-D" : "-d");
        args.Add(branchName);

        var r = await _runner.RunAsync("git", args, workingDirectory: null, cancellationToken);
        EnsureOk(r, "git branch -D/-d");
    }

    public async Task<string> GetStatusPorcelainAsync(string worktreePath, CancellationToken cancellationToken = default)
    {
        var r = await _runner.RunAsync("git", new[] { "-C", worktreePath, "status", "--porcelain" }, workingDirectory: null, cancellationToken);
        EnsureOk(r, "git status --porcelain");
        return r.StdOut;
    }

    private static void EnsureOk(CommandResult r, string displayName)
    {
        if (r.ExitCode == 0) return;

        var msg = new StringBuilder();
        msg.AppendLine($"{displayName} 执行失败（ExitCode={r.ExitCode}）。");
        if (!string.IsNullOrWhiteSpace(r.StdErr))
        {
            msg.AppendLine(r.StdErr.Trim());
        }
        else if (!string.IsNullOrWhiteSpace(r.StdOut))
        {
            msg.AppendLine(r.StdOut.Trim());
        }

        throw new GitException(msg.ToString().TrimEnd());
    }
}

