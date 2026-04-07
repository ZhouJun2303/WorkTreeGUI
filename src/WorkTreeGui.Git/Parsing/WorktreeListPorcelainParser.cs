using WorkTreeGui.Core.Models;

namespace WorkTreeGui.Git.Parsing;

public static class WorktreeListPorcelainParser
{
    public static IReadOnlyList<WorktreeInfo> Parse(string porcelainText)
    {
        // Format example (blocks separated by blank line):
        // worktree C:/repo-wt
        // HEAD 012345...
        // branch refs/heads/main
        // locked
        // prunable ...
        // (or detached)
        //
        var lines = porcelainText.Replace("\r\n", "\n").Split('\n');

        var results = new List<WorktreeInfo>();

        string? path = null;
        string? head = null;
        string? branch = null;
        bool detached = false;
        bool locked = false;
        bool prunable = false;

        void Flush()
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                Reset();
                return;
            }

            results.Add(new WorktreeInfo(
                Path: path!,
                HeadSha: head ?? string.Empty,
                BranchRef: branch,
                IsDetached: detached,
                IsLocked: locked,
                IsPrunable: prunable));

            Reset();
        }

        void Reset()
        {
            path = null;
            head = null;
            branch = null;
            detached = false;
            locked = false;
            prunable = false;
        }

        foreach (var raw in lines)
        {
            var line = raw.TrimEnd();

            if (line.Length == 0)
            {
                Flush();
                continue;
            }

            if (line.StartsWith("worktree ", StringComparison.Ordinal))
            {
                // 新块开始，先 flush 之前的（如果没有空行分隔）
                if (!string.IsNullOrWhiteSpace(path))
                {
                    Flush();
                }
                path = line["worktree ".Length..].Trim();
                continue;
            }

            if (line.StartsWith("HEAD ", StringComparison.Ordinal))
            {
                head = line["HEAD ".Length..].Trim();
                continue;
            }

            if (line.StartsWith("branch ", StringComparison.Ordinal))
            {
                branch = line["branch ".Length..].Trim();
                continue;
            }

            if (line.Equals("detached", StringComparison.Ordinal))
            {
                detached = true;
                continue;
            }

            if (line.StartsWith("locked", StringComparison.Ordinal))
            {
                locked = true;
                continue;
            }

            if (line.StartsWith("prunable", StringComparison.Ordinal))
            {
                prunable = true;
                continue;
            }
        }

        Flush();
        return results;
    }
}

