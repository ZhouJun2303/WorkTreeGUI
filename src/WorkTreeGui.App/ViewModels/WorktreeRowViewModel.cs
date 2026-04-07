using WorkTreeGui.Core.Models;

namespace WorkTreeGui.App.ViewModels;

public sealed class WorktreeRowViewModel : ObservableObject
{
    public WorktreeInfo Model { get; private set; }

    public string Path => Model.Path;
    public string HeadSha => Model.HeadSha;
    public string? BranchRef => Model.BranchRef;
    public bool IsDetached => Model.IsDetached;
    public bool IsLocked => Model.IsLocked;
    public bool IsPrunable => Model.IsPrunable;

    private string? _statusSummary;
    public string? StatusSummary
    {
        get => _statusSummary;
        set => SetProperty(ref _statusSummary, value);
    }

    public WorktreeRowViewModel(WorktreeInfo model)
    {
        Model = model;
    }
}

