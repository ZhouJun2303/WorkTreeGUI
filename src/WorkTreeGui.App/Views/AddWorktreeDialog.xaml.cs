using System.Windows;
using WorkTreeGui.App.Views.Support;

namespace WorkTreeGui.App.Views;

public partial class AddWorktreeDialog : Window
{
    public AddWorktreeDialogModel Model { get; }

    public AddWorktreeDialog(AddWorktreeDialogModel model)
    {
        Model = model;
        InitializeComponent();
        DataContext = model;
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "选择/创建 worktree 目录",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = true,
        };

        try
        {
            if (!string.IsNullOrWhiteSpace(Model.WorktreePath))
            {
                dialog.InitialDirectory = Model.WorktreePath;
            }
            else if (!string.IsNullOrWhiteSpace(Model.DefaultWorktreeBaseDir))
            {
                dialog.InitialDirectory = Model.DefaultWorktreeBaseDir;
            }
        }
        catch
        {
            // ignore
        }

        var result = dialog.ShowDialog();
        if (result != System.Windows.Forms.DialogResult.OK) return;

        Model.WorktreePath = dialog.SelectedPath;
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(Model.WorktreePath))
        {
            System.Windows.MessageBox.Show("请填写 worktree 路径。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        DialogResult = true;
        Close();
    }
}

