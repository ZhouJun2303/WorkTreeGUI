namespace WorkTreeGui.Core.Models;

public sealed record CreatedBranchRecord(
    RepositoryId RepositoryId,
    string WorktreePath,
    string BranchName
);

