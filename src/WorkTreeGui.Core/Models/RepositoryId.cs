namespace WorkTreeGui.Core.Models;

public readonly record struct RepositoryId(Guid Value)
{
    public static RepositoryId New() => new(Guid.NewGuid());
    public override string ToString() => Value.ToString("D");
}

