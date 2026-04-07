namespace WorkTreeGui.App.Views.Support;

public sealed record StartPointOption(string Value, string Display)
{
    public override string ToString() => Display;
}

