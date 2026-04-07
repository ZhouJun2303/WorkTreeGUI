namespace WorkTreeGui.Core.Models;

public sealed record WorktreeInfo(
    string Path,
    string HeadSha,
    string? BranchRef,
    bool IsDetached,
    bool IsLocked,
    bool IsPrunable
);

