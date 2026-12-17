using AutoBrowser.Helpers;
using AutoBrowser.Models;
using AutoBrowser.Views;
using Serilog;

namespace AutoBrowser.Services;

public class DialogService(IBrowserProvider browserProvider) : IDialogService
{
    private readonly IBrowserProvider _browserProvider = browserProvider ?? throw new ArgumentNullException(nameof(browserProvider));

    public RoutingRule? ShowAddRuleDialog()
    {
        try
        {
            Log.Information("ShowAddRuleDialog: Opening dialog");
            var dialog = new RuleEditorView(_browserProvider);
            var result = dialog.ShowDialog();
            Log.Information("ShowAddRuleDialog: Dialog result={Result}", result);
            return result == true ? dialog.Rule : null;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "ShowAddRuleDialog: Failed to show dialog");
            return null;
        }
    }

    public RoutingRule? ShowEditRuleDialog(RoutingRule existingRule)
    {
        try
        {
            Log.Information("ShowEditRuleDialog: Opening dialog for rule {RuleName}", existingRule.Name);
            var dialog = new RuleEditorView(_browserProvider, existingRule);
            var result = dialog.ShowDialog();
            Log.Information("ShowEditRuleDialog: Dialog result={Result}", result);
            return result == true ? dialog.Rule : null;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "ShowEditRuleDialog: Failed to show dialog for rule {RuleName}", existingRule.Name);
            return null;
        }
    }

    public string? ShowAddGroupDialog()
    {
        try
        {
            Log.Information("ShowAddGroupDialog: Opening dialog");
            var dialog = new GroupEditorView();
            var result = dialog.ShowDialog();
            Log.Information("ShowAddGroupDialog: Dialog result={Result}", result);
            return result == true ? dialog.GroupName : null;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "ShowAddGroupDialog: Failed to show dialog");
            return null;
        }
    }

    public string? ShowRenameGroupDialog(string currentName)
    {
        try
        {
            Log.Information("ShowRenameGroupDialog: Opening dialog for group {GroupName}", currentName);
            var dialog = new GroupEditorView(currentName);
            var result = dialog.ShowDialog();
            Log.Information("ShowRenameGroupDialog: Dialog result={Result}", result);
            return result == true ? dialog.GroupName : null;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "ShowRenameGroupDialog: Failed to show dialog for group {GroupName}", currentName);
            return null;
        }
    }

    public async Task<bool> ShowDeleteGroupDialogAsync(string groupName, int ruleCount)
    {
        try
        {
            Log.Information("ShowDeleteGroupDialog: Opening dialog for group {GroupName} with {RuleCount} rules", groupName, ruleCount);
            var ruleText = ruleCount == 1 ? "1 rule" : $"{ruleCount} rules";
            var content = $"Group \"{groupName}\" contains {ruleText}. Deleting the group also deletes its rules.";
            var confirmed = await MessageBoxHelper.ShowConfirmAsync("Delete Group", content, "Delete", "Cancel");
            Log.Information("ShowDeleteGroupDialog: Dialog result={Result}", confirmed);
            return confirmed;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "ShowDeleteGroupDialog: Failed to show dialog for group {GroupName}", groupName);
            return false;
        }
    }
}
