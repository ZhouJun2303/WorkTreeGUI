using System.IO;
using System.Windows;
using WorkTreeGui.App.Infrastructure;

namespace WorkTreeGui.App;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : System.Windows.Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        DispatcherUnhandledException += (_, args) =>
        {
            LogFatal(args.Exception);
            System.Windows.MessageBox.Show(args.Exception.ToString(), "未处理异常", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
            Shutdown(exitCode: 1);
        };

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
            {
                LogFatal(ex);
            }
        };

        base.OnStartup(e);
    }

    private static void LogFatal(Exception ex)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.AppDataDir);
            var path = Path.Combine(AppPaths.AppDataDir, "fatal.log");
            File.AppendAllText(path, $"[{DateTime.Now:O}]\n{ex}\n\n");
        }
        catch
        {
            // ignore
        }
    }
}

