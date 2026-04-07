using WorkTreeGui.Core.Models;

namespace WorkTreeGui.Core.Services;

public interface IGitService
{
    Task<string> GetGitVersionAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<WorktreeInfo>> ListWorktreesAsync(string repositoryPath, CancellationToken cancellationToken = default);

    Task AddWorktreeAsync(
        string repositoryPath,
        string worktreePath,
        string? branchName,
        string? startPoint,
        bool detach,
        CancellationToken cancellationToken = default);

    Task RemoveWorktreeAsync(string repositoryPath, string worktreePath, bool force, CancellationToken cancellationToken = default);
    Task PruneWorktreesAsync(string repositoryPath, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> ListRecentLocalBranchesAsync(string repositoryPath, int limit = 10, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<string>> ListRecentOriginBranchesAsync(string repositoryPath, int limit = 10, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CommitInfo>> ListRecentCommitsAsync(string repositoryPath, int limit = 10, CancellationToken cancellationToken = default);

    Task DeleteLocalBranchAsync(string repositoryPath, string branchName, bool force, CancellationToken cancellationToken = default);

    Task<string> GetStatusPorcelainAsync(string worktreePath, CancellationToken cancellationToken = default);
}

