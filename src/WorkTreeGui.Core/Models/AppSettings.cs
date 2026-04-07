namespace WorkTreeGui.Core.Models;

public sealed record AppSettings(
    IReadOnlyList<RepositoryInfo> Repositories,
    RepositoryId? LastRepositoryId,
    IReadOnlyList<CreatedBranchRecord>? CreatedBranches,
    IReadOnlyList<string>? RecentStartPoints
)
{
    public static AppSettings Empty { get; } = new(
        Array.Empty<RepositoryInfo>(),
        null,
        Array.Empty<CreatedBranchRecord>(),
        new[] { "HEAD" });
}

