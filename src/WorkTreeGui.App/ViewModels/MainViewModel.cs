using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using WorkTreeGui.App.Infrastructure;
using WorkTreeGui.App.Infrastructure.Logging;
using WorkTreeGui.App.Views;
using WorkTreeGui.App.Views.Support;
using WorkTreeGui.Core.Models;
using WorkTreeGui.Core.Services;
using WorkTreeGui.Git.Services;

namespace WorkTreeGui.App.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private readonly IAppSettingsStore _settingsStore;
    private readonly IGitService _git;
    private readonly AppLogger _logger;

    public ObservableCollection<RepositoryViewModel> Repositories { get; } = new();
    public ObservableCollection<WorktreeRowViewModel> Worktrees { get; } = new();
    private readonly List<CreatedBranchRecord> _createdBranches = new();
    private readonly List<string> _recentStartPoints = new();

    private RepositoryViewModel? _selectedRepository;
    public RepositoryViewModel? SelectedRepository
    {
        get => _selectedRepository;
        set
        {
            if (!SetProperty(ref _selectedRepository, value)) return;
            _ = LoadWorktreesAsync();
            RaiseCommandStates();
        }
    }

    private WorktreeRowViewModel? _selectedWorktree;
    public WorktreeRowViewModel? SelectedWorktree
    {
        get => _selectedWorktree;
        set
        {
            if (!SetProperty(ref _selectedWorktree, value)) return;
            _ = LoadStatusForSelectedAsync();
            RaiseCommandStates();
        }
    }

    private string _logText = "";
    public string LogText
    {
        get => _logText;
        set => SetProperty(ref _logText, value);
    }

    private string _statusText = "";
    public string StatusText
    {
        get => _statusText;
        set => SetProperty(ref _statusText, value);
    }

    private bool _isBusy;
    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (!SetProperty(ref _isBusy, value)) return;
            RaiseCommandStates();
        }
    }

    public RelayCommand AddRepositoryCommand { get; }
    public RelayCommand RemoveRepositoryCommand { get; }
    public RelayCommand RefreshWorktreesCommand { get; }
    public RelayCommand PruneWorktreesCommand { get; }
    public RelayCommand AddWorktreeCommand { get; }
    public RelayCommand RemoveWorktreeCommand { get; }
    public RelayCommand OpenSelectedWorktreeCommand { get; }
    public RelayCommand CopySelectedWorktreePathCommand { get; }
    public RelayCommand OpenSettingsFileCommand { get; }

    public MainViewModel()
    {
        _settingsStore = new JsonAppSettingsStore(AppPaths.SettingsJsonPath);
        _git = new GitService();
        _logger = new AppLogger(AppPaths.AppLogPath);
        _logger.LineWritten += line => LogText = (LogText + line + Environment.NewLine);

        AddRepositoryCommand = new RelayCommand(AddRepository, () => !IsBusy);
        RemoveRepositoryCommand = new RelayCommand(RemoveRepository, () => !IsBusy && SelectedRepository is not null);
        RefreshWorktreesCommand = new RelayCommand(async () => await LoadWorktreesAsync(), () => !IsBusy && SelectedRepository is not null);
        PruneWorktreesCommand = new RelayCommand(async () => await PruneAsync(), () => !IsBusy && SelectedRepository is not null);
        AddWorktreeCommand = new RelayCommand(async () => await AddWorktreeAsync(), () => !IsBusy && SelectedRepository is not null);
        RemoveWorktreeCommand = new RelayCommand(async () => await RemoveWorktreeAsync(), () => !IsBusy && SelectedRepository is not null && SelectedWorktree is not null);
        OpenSelectedWorktreeCommand = new RelayCommand(OpenSelectedWorktree, () => SelectedWorktree is not null);
        CopySelectedWorktreePathCommand = new RelayCommand(CopySelectedWorktreePath, () => SelectedWorktree is not null);
        OpenSettingsFileCommand = new RelayCommand(() => _ = OpenSettingsFileAsync(), () => !IsBusy);

        _ = InitializeAsync();
    }

    private async Task InitializeAsync()
    {
        try
        {
            _logger.Log(LogLevel.Info, await _git.GetGitVersionAsync());
        }
        catch (Exception ex)
        {
            _logger.Log(LogLevel.Error, ex, "获取 git 版本失败");
        }

        var settings = await _settingsStore.LoadAsync();
        foreach (var repo in settings.Repositories)
        {
            Repositories.Add(new RepositoryViewModel(repo));
        }
        _createdBranches.Clear();
        if (settings.CreatedBranches is not null)
        {
            _createdBranches.AddRange(settings.CreatedBranches);
        }

        _recentStartPoints.Clear();
        if (settings.RecentStartPoints is not null)
        {
            foreach (var s in settings.RecentStartPoints)
            {
                AddRecentStartPoint(s);
            }
        }
        AddRecentStartPoint("HEAD");

        if (settings.LastRepositoryId is { } lastId)
        {
            SelectedRepository = Repositories.FirstOrDefault(r => r.Id == lastId) ?? Repositories.FirstOrDefault();
        }
        else
        {
            SelectedRepository = Repositories.FirstOrDefault();
        }
    }

    private void AddRepository()
    {
        try
        {
            using var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "选择一个 Git 仓库根目录（包含 .git 或已初始化仓库）",
                UseDescriptionForTitle = true,
                ShowNewFolderButton = false,
            };

            var result = dialog.ShowDialog();
            if (result != System.Windows.Forms.DialogResult.OK) return;

            var path = dialog.SelectedPath;
            var name = System.IO.Path.GetFileName(path.TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar));
            if (string.IsNullOrWhiteSpace(name)) name = path;

            if (Repositories.Any(r => string.Equals(r.Path, path, StringComparison.OrdinalIgnoreCase)))
            {
                System.Windows.MessageBox.Show("该仓库已存在。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var repo = new RepositoryInfo(RepositoryId.New(), name, path);
            var vm = new RepositoryViewModel(repo);
            Repositories.Add(vm);
            SelectedRepository = vm;
            _ = SaveSettingsAsync();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void RemoveRepository()
    {
        var repo = SelectedRepository;
        if (repo is null) return;

        var confirm = System.Windows.MessageBox.Show(
            $"确定要从列表移除仓库？\n\n{repo.Path}\n\n（不会删除任何文件）",
            "确认",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        Repositories.Remove(repo);
        SelectedRepository = Repositories.FirstOrDefault();
        _ = SaveSettingsAsync();
    }

    private async Task SaveSettingsAsync()
    {
        var settings = new AppSettings(
            Repositories: Repositories.Select(r => r.Model).ToList(),
            LastRepositoryId: SelectedRepository?.Id,
            CreatedBranches: _createdBranches.ToList(),
            RecentStartPoints: _recentStartPoints.ToList());

        await _settingsStore.SaveAsync(settings);
    }

    private readonly Dictionary<string, string> _statusCache = new(StringComparer.OrdinalIgnoreCase);

    private async Task LoadWorktreesAsync()
    {
        if (SelectedRepository is null) return;

        IsBusy = true;
        try
        {
            Worktrees.Clear();
            StatusText = "";
            _statusCache.Clear();

            var list = await _git.ListWorktreesAsync(SelectedRepository.Path);
            foreach (var w in list)
            {
                Worktrees.Add(new WorktreeRowViewModel(w));
            }

            _logger.Log(LogLevel.Info, $"加载 worktree：{list.Count} 个");
            await SaveSettingsAsync();
        }
        catch (Exception ex)
        {
            _logger.Log(LogLevel.Error, ex, "加载 worktree 失败");
            System.Windows.MessageBox.Show(ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LoadStatusForSelectedAsync()
    {
        var wt = SelectedWorktree;
        if (wt is null) return;

        if (_statusCache.TryGetValue(wt.Path, out var cached))
        {
            StatusText = cached;
            return;
        }

        try
        {
            var s = await _git.GetStatusPorcelainAsync(wt.Path);
            s = string.IsNullOrWhiteSpace(s) ? "（干净：无未提交改动）" : s.TrimEnd();
            _statusCache[wt.Path] = s;
            StatusText = s;
        }
        catch (Exception ex)
        {
            StatusText = ex.Message;
        }
    }

    private async Task PruneAsync()
    {
        if (SelectedRepository is null) return;
        IsBusy = true;
        try
        {
            await _git.PruneWorktreesAsync(SelectedRepository.Path);
            _logger.Log(LogLevel.Info, "已执行 prune");
            await LoadWorktreesAsync();
        }
        catch (Exception ex)
        {
            _logger.Log(LogLevel.Error, ex, "prune 失败");
            System.Windows.MessageBox.Show(ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task AddWorktreeAsync()
    {
        if (SelectedRepository is null) return;

        IReadOnlyList<string> repoRecents;
        try
        {
            // 默认应优先选 origin 的最新分支（按 committerdate 排序）
            var originRecents = await _git.ListRecentOriginBranchesAsync(SelectedRepository.Path, limit: 10);
            var localRecents = await _git.ListRecentLocalBranchesAsync(SelectedRepository.Path, limit: 10);
            var commitRecents = await _git.ListRecentCommitsAsync(SelectedRepository.Path, limit: 10);

            var merged = new List<StartPointOption>();
            void AddMany(IEnumerable<StartPointOption> src)
            {
                foreach (var s in src)
                {
                    if (string.IsNullOrWhiteSpace(s.Value)) continue;
                    var t = s.Value.Trim();
                    if (merged.Any(x => string.Equals(x.Value, t, StringComparison.OrdinalIgnoreCase))) continue;
                    merged.Add(s with { Value = t });
                    if (merged.Count >= 10) break;
                }
            }

            AddMany(originRecents.Select(x => new StartPointOption(x, x)));
            AddMany(localRecents.Select(x => new StartPointOption(x, x)));
            AddMany(new[] { new StartPointOption("HEAD", "HEAD") });

            // 如果分支不足 10 条，用最近提交补齐（起点支持 commit SHA）
            if (merged.Count < 10)
            {
                AddMany(commitRecents.Select(c =>
                    new StartPointOption(
                        c.Sha,
                        $"{c.Sha}  {c.Subject}  ({c.Author})")));
            }

            repoRecents = merged.Select(x => x.Value).ToList();

            // 直接用 merged 作为下拉选项
            var model = new AddWorktreeDialogModel(SelectedRepository.Path, merged);
            var dialog = new AddWorktreeDialog(model)
            {
                Owner = System.Windows.Application.Current.MainWindow
            };

            if (dialog.ShowDialog() != true) return;

            await AddWorktreeFromDialogAsync(model);
            return;
        }
        catch (Exception ex)
        {
            _logger.Log(LogLevel.Warn, ex, "读取仓库最近分支失败，回退到本地历史起点");
            repoRecents = _recentStartPoints;
        }

        // 回退模式：把本地历史当作简单选项
        var fallback = new List<StartPointOption>();
        foreach (var s in repoRecents)
        {
            if (string.IsNullOrWhiteSpace(s)) continue;
            var t = s.Trim();
            if (fallback.Any(x => string.Equals(x.Value, t, StringComparison.OrdinalIgnoreCase))) continue;
            fallback.Add(new StartPointOption(t, t));
            if (fallback.Count >= 10) break;
        }
        if (!fallback.Any(x => string.Equals(x.Value, "HEAD", StringComparison.OrdinalIgnoreCase)))
        {
            fallback.Add(new StartPointOption("HEAD", "HEAD"));
        }

        var fallbackModel = new AddWorktreeDialogModel(SelectedRepository.Path, fallback);
        var fallbackDialog = new AddWorktreeDialog(fallbackModel)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };

        if (fallbackDialog.ShowDialog() != true) return;

        await AddWorktreeFromDialogAsync(fallbackModel);
    }

    private async Task AddWorktreeFromDialogAsync(AddWorktreeDialogModel model)
    {
        IsBusy = true;
        try
        {
            // 确保默认 .worktree 目录存在
            if (!string.IsNullOrWhiteSpace(model.DefaultWorktreeBaseDir))
            {
                System.IO.Directory.CreateDirectory(model.DefaultWorktreeBaseDir);
            }

            var repoPath = SelectedRepository?.Path;
            if (string.IsNullOrWhiteSpace(repoPath))
            {
                throw new InvalidOperationException("未选择仓库。");
            }

            await _git.AddWorktreeAsync(
                repositoryPath: repoPath,
                worktreePath: model.WorktreePath,
                branchName: string.IsNullOrWhiteSpace(model.BranchName) ? null : model.BranchName!.Trim(),
                startPoint: string.IsNullOrWhiteSpace(model.StartPoint) ? null : model.StartPoint!.Trim(),
                detach: model.Detach);

            AddRecentStartPoint(model.StartPoint);

            // 记录：只要我们用了 -b 创建分支，就认为是“临时创建的分支”
            if (!string.IsNullOrWhiteSpace(model.BranchName))
            {
                _createdBranches.RemoveAll(x =>
                    x.RepositoryId == SelectedRepository!.Id &&
                    string.Equals(x.WorktreePath, model.WorktreePath, StringComparison.OrdinalIgnoreCase));
                _createdBranches.Add(new CreatedBranchRecord(SelectedRepository!.Id, model.WorktreePath, model.BranchName!.Trim()));
            }

            await SaveSettingsAsync();

            _logger.Log(LogLevel.Info, $"已新增 worktree: {model.WorktreePath}");
            await LoadWorktreesAsync();
        }
        catch (Exception ex)
        {
            _logger.Log(LogLevel.Error, ex, "新增 worktree 失败");
            System.Windows.MessageBox.Show(ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task RemoveWorktreeAsync()
    {
        if (SelectedRepository is null || SelectedWorktree is null) return;
        var removingWorktreePath = SelectedWorktree.Path;

        var msg =
            $"确定要删除 worktree？\n\n{removingWorktreePath}\n\n" +
            "选择“是”将使用 --force（可能丢失未提交改动）。\n" +
            "选择“否”将普通删除。\n";

        var choice = System.Windows.MessageBox.Show(msg, "确认删除", MessageBoxButton.YesNoCancel, MessageBoxImage.Warning);
        if (choice == MessageBoxResult.Cancel) return;

        var force = choice == MessageBoxResult.Yes;

        IsBusy = true;
        try
        {
            await _git.RemoveWorktreeAsync(SelectedRepository.Path, removingWorktreePath, force);
            _logger.Log(LogLevel.Warn, force ? $"已删除 worktree（force）: {removingWorktreePath}" : $"已删除 worktree: {removingWorktreePath}");

            // 如果该 worktree 对应的分支是“本工具创建的”，则提示是否删除分支
            var created = _createdBranches.FirstOrDefault(x =>
                x.RepositoryId == SelectedRepository.Id &&
                string.Equals(x.WorktreePath, removingWorktreePath, StringComparison.OrdinalIgnoreCase));

            if (created is not null && !string.IsNullOrWhiteSpace(created.BranchName))
            {
                var delBranch = System.Windows.MessageBox.Show(
                    $"检测到该 worktree 可能使用了本工具创建的分支：\n\n{created.BranchName}\n\n是否同时删除该本地分支？\n（将使用 git branch -D）",
                    "删除分支",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question);

                if (delBranch == MessageBoxResult.Yes)
                {
                    await _git.DeleteLocalBranchAsync(SelectedRepository.Path, created.BranchName, force: true);
                    _logger.Log(LogLevel.Warn, $"已删除本地分支（-D）: {created.BranchName}");
                }

                _createdBranches.RemoveAll(x =>
                    x.RepositoryId == SelectedRepository.Id &&
                    string.Equals(x.WorktreePath, removingWorktreePath, StringComparison.OrdinalIgnoreCase));
                await SaveSettingsAsync();
            }

            await LoadWorktreesAsync();
        }
        catch (Exception ex)
        {
            _logger.Log(LogLevel.Error, ex, "删除 worktree 失败");
            System.Windows.MessageBox.Show(ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void OpenSelectedWorktree()
    {
        if (SelectedWorktree is null) return;
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = SelectedWorktree.Path,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    public void OpenSelectedRepository()
    {
        if (SelectedRepository is null) return;
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = SelectedRepository.Path,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void AddRecentStartPoint(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return;
        s = s.Trim();
        _recentStartPoints.RemoveAll(x => string.Equals(x, s, StringComparison.OrdinalIgnoreCase));
        _recentStartPoints.Insert(0, s);
        if (_recentStartPoints.Count > 10)
        {
            _recentStartPoints.RemoveRange(10, _recentStartPoints.Count - 10);
        }
    }

    private void CopySelectedWorktreePath()
    {
        if (SelectedWorktree is null) return;
        System.Windows.Clipboard.SetText(SelectedWorktree.Path);
        _logger.Log(LogLevel.Info, "已复制路径到剪贴板");
    }

    private async Task OpenSettingsFileAsync()
    {
        try
        {
            // 让路径“可见”：如果还没生成配置文件，则先落盘一次
            if (!File.Exists(AppPaths.SettingsJsonPath))
            {
                await SaveSettingsAsync();
            }

            var path = AppPaths.SettingsJsonPath;

            if (File.Exists(path))
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "explorer.exe",
                    Arguments = $"/select,\"{path}\"",
                    UseShellExecute = true
                });
            }
            else
            {
                // 极端情况：保存失败或权限问题，至少打开目录
                Process.Start(new ProcessStartInfo
                {
                    FileName = AppPaths.AppDataDir,
                    UseShellExecute = true
                });
            }
        }
        catch (Exception ex)
        {
            _logger.Log(LogLevel.Error, ex, "打开配置文件失败");
            System.Windows.MessageBox.Show(ex.Message, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void RaiseCommandStates()
    {
        AddRepositoryCommand.RaiseCanExecuteChanged();
        RemoveRepositoryCommand.RaiseCanExecuteChanged();
        RefreshWorktreesCommand.RaiseCanExecuteChanged();
        PruneWorktreesCommand.RaiseCanExecuteChanged();
        AddWorktreeCommand.RaiseCanExecuteChanged();
        RemoveWorktreeCommand.RaiseCanExecuteChanged();
        OpenSelectedWorktreeCommand.RaiseCanExecuteChanged();
        CopySelectedWorktreePathCommand.RaiseCanExecuteChanged();
        OpenSettingsFileCommand.RaiseCanExecuteChanged();
    }
}

