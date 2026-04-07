using System.Windows;
using System.Windows.Input;
using WorkTreeGui.App.ViewModels;

namespace WorkTreeGui.App;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel();
    }

    private void Worktrees_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is MainViewModel vm)
        {
            vm.OpenSelectedWorktreeCommand.Execute(null);
        }
    }

    private void Repositories_DoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is MainViewModel vm)
        {
            vm.OpenSelectedRepository();
        }
    }
}