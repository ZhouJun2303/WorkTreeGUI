using WorkTreeGui.Core.Models;

namespace WorkTreeGui.App.ViewModels;

public sealed class RepositoryViewModel : ObservableObject
{
    public RepositoryInfo Model { get; }

    public RepositoryId Id => Model.Id;
    public string Name => Model.Name;
    public string Path => Model.Path;

    public RepositoryViewModel(RepositoryInfo model)
    {
        Model = model;
    }

    public override string ToString() => Name;
}

