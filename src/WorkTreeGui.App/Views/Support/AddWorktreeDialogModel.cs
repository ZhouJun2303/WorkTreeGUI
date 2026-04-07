using System.Collections.ObjectModel;
using WorkTreeGui.App.ViewModels;

namespace WorkTreeGui.App.Views.Support;

public sealed class AddWorktreeDialogModel : ObservableObject
{
    private string _worktreePath = "";
    public string WorktreePath
    {
        get => _worktreePath;
        set
        {
            if (!SetProperty(ref _worktreePath, value)) return;
            if (!_isUpdatingAutoPath)
            {
                IsWorktreePathAuto = false;
            }
        }
    }

    private string? _branchName;
    public string? BranchName
    {
        get => _branchName;
        set
        {
            if (!SetProperty(ref _branchName, value)) return;
            if (IsWorktreePathAuto)
            {
                UpdateAutoWorktreePath();
            }
        }
    }

    private string? _startPoint;
    public string? StartPoint
    {
        get => _startPoint;
        set => SetProperty(ref _startPoint, value);
    }

    public ObservableCollection<StartPointOption> RecentStartPoints { get; } = new();

    private bool _detach;
    public bool Detach
    {
        get => _detach;
        set => SetProperty(ref _detach, value);
    }

    public string RepositoryRootPath { get; }
    public string DefaultWorktreeBaseDir { get; }

    private bool _isWorktreePathAuto = true;
    public bool IsWorktreePathAuto
    {
        get => _isWorktreePathAuto;
        set => SetProperty(ref _isWorktreePathAuto, value);
    }

    private bool _isUpdatingAutoPath;

    public AddWorktreeDialogModel(string repositoryRootPath, IEnumerable<StartPointOption> recentStartPoints)
    {
        RepositoryRootPath = repositoryRootPath;
        DefaultWorktreeBaseDir = System.IO.Path.Combine(repositoryRootPath, ".worktree");

        // 默认值
        foreach (var s in recentStartPoints ?? Array.Empty<StartPointOption>())
        {
            if (string.IsNullOrWhiteSpace(s.Value)) continue;
            var t = s.Value.Trim();
            if (RecentStartPoints.Any(x => string.Equals(x.Value, t, StringComparison.OrdinalIgnoreCase))) continue;
            RecentStartPoints.Add(s with { Value = t });
            if (RecentStartPoints.Count >= 10) break;
        }
        if (!RecentStartPoints.Any(x => string.Equals(x.Value, "HEAD", StringComparison.OrdinalIgnoreCase)))
        {
            RecentStartPoints.Add(new StartPointOption("HEAD", "HEAD"));
        }

        StartPoint = RecentStartPoints.FirstOrDefault()?.Value ?? "HEAD";
        Detach = false;
        BranchName = $"wt/{DateTime.Now:yyyyMMdd-HHmmss}";

        UpdateAutoWorktreePath();
    }

    public void UpdateAutoWorktreePath()
    {
        try
        {
            var safe = MakeSafeName(BranchName) ?? $"wt-{DateTime.Now:yyyyMMdd-HHmmss}";
            var path = System.IO.Path.Combine(DefaultWorktreeBaseDir, safe);

            _isUpdatingAutoPath = true;
            WorktreePath = path;
        }
        finally
        {
            _isUpdatingAutoPath = false;
        }
    }

    private static string? MakeSafeName(string? branchName)
    {
        if (string.IsNullOrWhiteSpace(branchName)) return null;

        var s = branchName.Trim();
        // 分支名常见包含 /，这里把 / 转成 -
        s = s.Replace('/', '-').Replace('\\', '-');

        foreach (var c in System.IO.Path.GetInvalidFileNameChars())
        {
            s = s.Replace(c, '-');
        }

        s = s.Trim('-');
        return string.IsNullOrWhiteSpace(s) ? null : s;
    }
}

