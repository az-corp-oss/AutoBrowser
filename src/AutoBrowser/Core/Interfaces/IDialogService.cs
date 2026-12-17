using AutoBrowser.Models;

namespace AutoBrowser.Services;

public interface IDialogService
{
    RoutingRule? ShowAddRuleDialog();
    RoutingRule? ShowEditRuleDialog(RoutingRule existingRule);
    string? ShowAddGroupDialog();
    string? ShowRenameGroupDialog(string currentName);
    Task<bool> ShowDeleteGroupDialogAsync(string groupName, int ruleCount);
}
