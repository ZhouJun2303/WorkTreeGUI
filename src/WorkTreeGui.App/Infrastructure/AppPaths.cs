using System.IO;

namespace WorkTreeGui.App.Infrastructure;

public static class AppPaths
{
    public static string AppDataDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "WorkTreeGUI");

    public static string SettingsJsonPath =>
        Path.Combine(AppDataDir, "settings.json");

    public static string AppLogPath =>
        Path.Combine(AppDataDir, "app.log");
}

