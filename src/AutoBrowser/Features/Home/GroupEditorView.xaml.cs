using System.Windows;
using AutoBrowser.Helpers;
using Serilog;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace AutoBrowser.Views;

public partial class GroupEditorView : FluentWindow
{
    public string GroupName { get; private set; } = string.Empty;

    public GroupEditorView(string? initialName = null)
    {
        SystemThemeWatcher.Watch(this);
        InitializeComponent();
        Owner = Application.Current.MainWindow;

        if (!string.IsNullOrEmpty(initialName))
        {
            Title = "Rename Group";
            NameBox.Text = initialName;
        }

        Loaded += (_, _) =>
        {
            NameBox.Focus();
            NameBox.SelectAll();
        };
    }

    private async void Ok_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await Ok_ClickCore();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Unhandled exception in GroupEditorView.Ok_Click");
        }
    }

    private async Task Ok_ClickCore()
    {
        var name = NameBox.Text.Trim();
        Log.Information("GroupEditorView: OK clicked with name '{Name}'", name);

        if (name.Length == 0)
        {
            Log.Warning("GroupEditorView: Validation failed - empty group name");
            await MessageBoxHelper.ShowAsync("Validation", "Group name is required.");
            return;
        }

        GroupName = name;
        DialogResult = true;
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }
}
