using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using AutoBrowser.Helpers;
using AutoBrowser.Models;
using AutoBrowser.Services;
using AutoBrowser.Views;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Serilog;

namespace AutoBrowser.ViewModels;

public partial class HomeViewModel : ObservableObject
{
    private readonly IRuleService _ruleService;
    private readonly IDefaultBrowserService _defaultBrowserService;
    private readonly ISettingsService _settingsService;
    private readonly IDialogService _dialogService;
    private readonly UpdateService _updateService;
    private readonly IBrowserProvider _browserProvider;
    private readonly INotificationService _notificationService;
    private readonly IEnumerable<IBrowserLauncher> _launchers;
    private bool _isSyncing;
    private readonly Dictionary<RoutingRule, RuleGroup> _ruleGroupMap = new();

    public ObservableCollection<RuleGroup> Groups { get; } = [];
    public ObservableCollection<RoutingRule> Rules { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VisibleRules))]
    [NotifyPropertyChangedFor(nameof(HasVisibleRules))]
    [NotifyCanExecuteChangedFor(nameof(EditGroupCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteGroupCommand))]
    private RuleGroup? _activeGroup;

    private ObservableCollection<RoutingRule>? _activeGroupRules;

    public IEnumerable<RoutingRule> VisibleRules => ActiveGroup?.Rules ?? [];
    public bool HasVisibleRules => ActiveGroup?.Rules.Count > 0;

    partial void OnActiveGroupChanged(RuleGroup? value)
    {
        if (_activeGroupRules is not null)
        {
            _activeGroupRules.CollectionChanged -= ActiveGroupRules_CollectionChanged;
        }

        _activeGroupRules = value?.Rules;
        if (_activeGroupRules is not null)
        {
            _activeGroupRules.CollectionChanged += ActiveGroupRules_CollectionChanged;
        }
    }

    private void ActiveGroupRules_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(HasVisibleRules));
    }

    private void EnsureActiveGroup()
    {
        if (ActiveGroup is not null) return;

        var group = Groups.FirstOrDefault();
        if (group is not null)
        {
            ActiveGroup = group;
        }
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelectedRule))]
    [NotifyPropertyChangedFor(nameof(HasSelectedGroup))]
    [NotifyPropertyChangedFor(nameof(SelectedRule))]
    [NotifyPropertyChangedFor(nameof(SelectedGroup))]
    [NotifyCanExecuteChangedFor(nameof(EditRuleCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteRuleCommand))]
    [NotifyCanExecuteChangedFor(nameof(MoveUpCommand))]
    [NotifyCanExecuteChangedFor(nameof(MoveDownCommand))]
    [NotifyCanExecuteChangedFor(nameof(MoveRuleToGroupCommand))]
    [NotifyCanExecuteChangedFor(nameof(EditGroupCommand))]
    [NotifyCanExecuteChangedFor(nameof(DeleteGroupCommand))]
    private object? _selectedItem;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(MoveRuleToGroupCommand))]
    private RuleGroup? _moveTargetGroup;

    [ObservableProperty]
    private string _status = "Ready";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCheckForUpdate))]
    private bool _isCheckingUpdate;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCheckForUpdate))]
    private bool _isDownloadingUpdate;

    [ObservableProperty]
    private string _updateStatus = "";

    public RuleGroup? SelectedGroup
    {
        get => SelectedItem as RuleGroup;
        set => SelectedItem = value;
    }

    public RoutingRule? SelectedRule
    {
        get => SelectedItem as RoutingRule;
        set => SelectedItem = value;
    }

    public bool HasSelectedRule => SelectedRule is not null;
    public bool HasSelectedGroup => SelectedGroup is not null;
    public bool CanCheckForUpdate => !IsCheckingUpdate && !IsDownloadingUpdate;

    public HomeViewModel(
        IRuleService ruleService,
        IDefaultBrowserService defaultBrowserService,
        ISettingsService settingsService,
        IDialogService dialogService,
        UpdateService updateService,
        IBrowserProvider browserProvider,
        INotificationService notificationService,
        IEnumerable<IBrowserLauncher> launchers)
    {
        _ruleService = ruleService ?? throw new ArgumentNullException(nameof(ruleService));
        _defaultBrowserService = defaultBrowserService ?? throw new ArgumentNullException(nameof(defaultBrowserService));
        _settingsService = settingsService ?? throw new ArgumentNullException(nameof(settingsService));
        _dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));
        _updateService = updateService ?? throw new ArgumentNullException(nameof(updateService));
        _browserProvider = browserProvider ?? throw new ArgumentNullException(nameof(browserProvider));
        _notificationService = notificationService ?? throw new ArgumentNullException(nameof(notificationService));
        _launchers = launchers ?? throw new ArgumentNullException(nameof(launchers));

        LoadGroups();

        Groups.CollectionChanged += Groups_CollectionChanged;
        foreach (var group in Groups)
        {
            SubscribeToGroupEvents(group);
        }

        Rules.CollectionChanged += Rules_CollectionChanged;
        foreach (var rule in Rules)
        {
            rule.PropertyChanged += Rule_PropertyChanged;
        }

        EnsureActiveGroup();
    }

    private void Groups_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_isSyncing) return;

        _isSyncing = true;
        try
        {
            if (e.OldItems is not null)
            {
                foreach (RuleGroup group in e.OldItems)
                {
                    UnsubscribeFromGroupEvents(group);
                    if (SelectedItem == group)
                    {
                        SelectedItem = null;
                    }
                    if (ActiveGroup == group)
                    {
                        ActiveGroup = null;
                        EnsureActiveGroup();
                    }
                    foreach (var rule in group.Rules)
                    {
                        rule.PropertyChanged -= Rule_PropertyChanged;
                        if (SelectedItem == rule)
                        {
                            SelectedItem = null;
                        }
                        Rules.Remove(rule);
                        _ruleGroupMap.Remove(rule);
                    }
                }
            }

            if (e.NewItems is not null)
            {
                foreach (RuleGroup group in e.NewItems)
                {
                    SubscribeToGroupEvents(group);
                    foreach (var rule in group.Rules)
                    {
                        rule.PropertyChanged += Rule_PropertyChanged;
                        Rules.Add(rule);
                        _ruleGroupMap[rule] = group;
                    }
                }

                EnsureActiveGroup();
            }
        }
        finally
        {
            _isSyncing = false;
        }

        DeleteGroupCommand.NotifyCanExecuteChanged();
        SaveGroups();
    }

    private void SubscribeToGroupEvents(RuleGroup group)
    {
        group.PropertyChanged += Group_PropertyChanged;
        group.Rules.CollectionChanged += GroupRules_CollectionChanged;
    }

    private void UnsubscribeFromGroupEvents(RuleGroup group)
    {
        group.PropertyChanged -= Group_PropertyChanged;
        group.Rules.CollectionChanged -= GroupRules_CollectionChanged;
    }

    private void Group_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        SaveGroups();
    }

    private void GroupRules_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_isSyncing) return;

        _isSyncing = true;
        try
        {
            if (e.OldItems is not null)
            {
                foreach (RoutingRule rule in e.OldItems)
                {
                    rule.PropertyChanged -= Rule_PropertyChanged;
                }
            }

            RebuildFlatRules();
        }
        finally
        {
            _isSyncing = false;
        }

        SaveGroups();
    }

    private void RebuildFlatRules()
    {
        // Unsubscribe all current rules first to avoid memory leaks
        foreach (var rule in Rules)
        {
            rule.PropertyChanged -= Rule_PropertyChanged;
        }

        Rules.Clear();
        _ruleGroupMap.Clear();

        foreach (var group in Groups)
        {
            foreach (var rule in group.Rules)
            {
                Rules.Add(rule);
                _ruleGroupMap[rule] = group;
                rule.PropertyChanged += Rule_PropertyChanged;
            }
        }
    }

    private void Rules_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (_isSyncing) return;

        _isSyncing = true;
        try
        {
            if (e.Action == NotifyCollectionChangedAction.Reset)
            {
                foreach (var rule in _ruleGroupMap.Keys)
                {
                    rule.PropertyChanged -= Rule_PropertyChanged;
                }
                if (SelectedItem is RoutingRule)
                {
                    SelectedItem = null;
                }
                foreach (var group in Groups)
                    group.Rules.Clear();
                _ruleGroupMap.Clear();
            }
            else
            {
                if (e.OldItems is not null)
                {
                    foreach (RoutingRule rule in e.OldItems)
                    {
                        rule.PropertyChanged -= Rule_PropertyChanged;
                        if (SelectedItem == rule)
                        {
                            SelectedItem = null;
                        }
                        if (_ruleGroupMap.TryGetValue(rule, out var group))
                        {
                            group.Rules.Remove(rule);
                            _ruleGroupMap.Remove(rule);
                        }
                    }
                }

                if (e.NewItems is not null)
                {
                    var targetGroup = Groups.FirstOrDefault();
                    if (targetGroup == null)
                    {
                        targetGroup = new RuleGroup
                        {
                            Id = UlidHelper.NewUlid(),
                            Name = "Default",
                            IsEnabled = true,
                            Sequence = 1
                        };
                        Groups.Add(targetGroup);
                    }

                    foreach (RoutingRule rule in e.NewItems)
                    {
                        rule.PropertyChanged += Rule_PropertyChanged;
                        targetGroup.Rules.Add(rule);
                        _ruleGroupMap[rule] = targetGroup;
                    }
                }

                if (e.Action == NotifyCollectionChangedAction.Move)
                {
                    foreach (var group in Groups)
                    {
                        var groupRulesOrdered = Rules.Where(r => _ruleGroupMap.TryGetValue(r, out var g) && g == group).ToList();
                        group.Rules.Clear();
                        foreach (var r in groupRulesOrdered)
                        {
                            group.Rules.Add(r);
                        }
                    }
                }
            }
        }
        finally
        {
            _isSyncing = false;
        }

        SaveGroups();
    }

    private void Rule_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        SaveGroups();
    }

    private void LoadGroups()
    {
        _isSyncing = true;
        Groups.Clear();
        Rules.Clear();
        _ruleGroupMap.Clear();

        var groups = _ruleService.LoadGroups();
        foreach (var group in groups)
        {
            Groups.Add(group);
            foreach (var rule in group.Rules)
            {
                Rules.Add(rule);
                _ruleGroupMap[rule] = group;
            }
        }
        _isSyncing = false;
    }

    private void SaveGroups()
    {
        _ruleService.SaveGroups([.. Groups]);
    }

    private void UpdateGroupSequences(RuleGroup group)
    {
        for (int i = 0; i < group.Rules.Count; i++)
        {
            group.Rules[i].Sequence = i + 1;
        }
    }

    public void RenameGroup(RuleGroup group, string name)
    {
        if (group is null) return;

        var trimmed = name.Trim();
        if (trimmed.Length == 0 || string.Equals(group.Name, trimmed, StringComparison.Ordinal)) return;

        if (HasGroupNamed(trimmed, group))
        {
            Status = $"Group \"{trimmed}\" already exists";
            return;
        }

        group.Name = trimmed;
        Status = $"Group \"{trimmed}\" renamed";
    }

    private bool HasGroupNamed(string name, RuleGroup? except = null) =>
        Groups.Any(g => !ReferenceEquals(g, except) && string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase));

    [RelayCommand]
    private void AddGroup()
    {
        Log.Information("AddGroup called");
        var name = _dialogService.ShowAddGroupDialog();
        if (string.IsNullOrWhiteSpace(name))
        {
            Log.Debug("AddGroup cancelled or empty name");
            return;
        }

        var trimmed = name.Trim();
        if (HasGroupNamed(trimmed))
        {
            Log.Warning("AddGroup: group name '{Name}' already exists", trimmed);
            Status = $"Group \"{trimmed}\" already exists";
            return;
        }

        var group = new RuleGroup
        {
            Id = UlidHelper.NewUlid(),
            Name = trimmed,
            IsEnabled = true,
            Sequence = Groups.Count == 0 ? 1 : Groups.Max(g => g.Sequence) + 1
        };

        Groups.Add(group);
        ActiveGroup = group;
        SaveGroups();
        Status = $"Group \"{trimmed}\" added";
        Log.Information("AddGroup completed: group '{Name}' added with sequence {Sequence}", trimmed, group.Sequence);
    }

    private bool CanEditGroup => (ActiveGroup ?? SelectedGroup) is not null;

    [RelayCommand(CanExecute = nameof(CanEditGroup))]
    private void EditGroup()
    {
        var group = ActiveGroup ?? SelectedGroup;
        if (group is null) return;

        Log.Information("EditGroup called for group '{Name}'", group.Name);
        var name = _dialogService.ShowRenameGroupDialog(group.Name);
        if (name is null)
        {
            Log.Debug("EditGroup cancelled");
            return;
        }

        RenameGroup(group, name);
    }

    private bool CanDeleteGroup => (ActiveGroup ?? SelectedGroup) is not null && Groups.Count > 1;

    [RelayCommand(CanExecute = nameof(CanDeleteGroup))]
    private async Task DeleteGroupAsync()
    {
        var group = ActiveGroup ?? SelectedGroup;
        if (group is null || Groups.Count <= 1) return;

        Log.Information("DeleteGroup called for group '{Name}' with {RuleCount} rules", group.Name, group.Rules.Count);
        var confirmed = await _dialogService.ShowDeleteGroupDialogAsync(group.Name, group.Rules.Count);
        if (!confirmed)
        {
            Log.Debug("DeleteGroup cancelled");
            return;
        }

        var name = group.Name;
        var index = Groups.IndexOf(group);
        if (index < 0) return;

        Groups.Remove(group);

        ActiveGroup = Groups.Count == 0 ? null : Groups[Math.Min(index, Groups.Count - 1)];

        if (MoveTargetGroup is not null && !Groups.Contains(MoveTargetGroup))
        {
            MoveTargetGroup = null;
        }

        SaveGroups();
        Status = $"Group \"{name}\" deleted";
        Log.Information("DeleteGroup completed: group '{Name}' deleted", name);
    }

    [RelayCommand]
    private void AddRule()
    {
        var rule = _dialogService.ShowAddRuleDialog();
        if (rule != null)
        {
            var targetGroup = ActiveGroup ?? SelectedGroup ?? Groups.FirstOrDefault();
            if (targetGroup == null)
            {
                targetGroup = new RuleGroup
                {
                    Id = UlidHelper.NewUlid(),
                    Name = "Default",
                    IsEnabled = true,
                    Sequence = 1
                };
                Groups.Add(targetGroup);
            }

            ActiveGroup = targetGroup;
            _isSyncing = true;
            try
            {
                targetGroup.Rules.Add(rule);
                UpdateGroupSequences(targetGroup);
                Rules.Add(rule);
                _ruleGroupMap[rule] = targetGroup;
                rule.PropertyChanged += Rule_PropertyChanged;
            }
            finally
            {
                _isSyncing = false;
            }

            SelectedItem = rule;
            SaveGroups();
            Status = $"Rule \"{rule.Name}\" added";
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelectedRule))]
    private void EditRule()
    {
        if (SelectedRule is null) return;

        var group = Groups.FirstOrDefault(g => g.Rules.Contains(SelectedRule));
        if (group == null) return;

        var index = group.Rules.IndexOf(SelectedRule);
        var oldRule = SelectedRule;
        var rule = _dialogService.ShowEditRuleDialog(oldRule);
        if (rule != null)
        {
            oldRule.PropertyChanged -= Rule_PropertyChanged;
            _isSyncing = true;
            try
            {
                var flatIndex = Rules.IndexOf(oldRule);
                if (flatIndex >= 0)
                {
                    Rules[flatIndex] = rule;
                }
                group.Rules[index] = rule;
                _ruleGroupMap.Remove(oldRule);
                _ruleGroupMap[rule] = group;
                rule.PropertyChanged += Rule_PropertyChanged;
            }
            finally
            {
                _isSyncing = false;
            }

            SelectedItem = rule;
            SaveGroups();
            Status = $"Rule \"{rule.Name}\" updated";
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelectedRule))]
    private void DeleteRule()
    {
        if (SelectedRule is null) return;
        var name = SelectedRule.Name;
        var rule = SelectedRule;

        var group = Groups.FirstOrDefault(g => g.Rules.Contains(rule));
        if (group != null)
        {
            rule.PropertyChanged -= Rule_PropertyChanged;
            _isSyncing = true;
            try
            {
                group.Rules.Remove(rule);
                UpdateGroupSequences(group);
                Rules.Remove(rule);
                _ruleGroupMap.Remove(rule);
            }
            finally
            {
                _isSyncing = false;
            }

            SelectedItem = null;
            SaveGroups();
            Status = $"Rule \"{name}\" deleted";
        }
    }

    [RelayCommand(CanExecute = nameof(HasSelectedRule))]
    private void MoveUp() => MoveRule(-1);

    [RelayCommand(CanExecute = nameof(HasSelectedRule))]
    private void MoveDown() => MoveRule(1);

    private void MoveRule(int direction)
    {
        if (SelectedRule is null) return;

        var group = Groups.FirstOrDefault(g => g.Rules.Contains(SelectedRule));
        if (group == null) return;

        var index = group.Rules.IndexOf(SelectedRule);
        var newIndex = index + direction;
        if (newIndex < 0 || newIndex >= group.Rules.Count) return;

        _isSyncing = true;
        try
        {
            group.Rules.Move(index, newIndex);
            UpdateGroupSequences(group);

            var flatIndex = Rules.IndexOf(SelectedRule);
            var newFlatIndex = flatIndex + direction;
            if (newFlatIndex >= 0 && newFlatIndex < Rules.Count)
            {
                Rules.Move(flatIndex, newFlatIndex);
            }
        }
        finally
        {
            _isSyncing = false;
        }

        SaveGroups();
        Status = $"Rule \"{SelectedRule.Name}\" moved";
    }

    private bool CanMoveRuleToGroup =>
        SelectedRule is not null &&
        MoveTargetGroup is not null &&
        !ReferenceEquals(MoveTargetGroup, Groups.FirstOrDefault(g => g.Rules.Contains(SelectedRule)));

    [RelayCommand(CanExecute = nameof(CanMoveRuleToGroup))]
    private void MoveRuleToGroup()
    {
        if (SelectedRule is null || MoveTargetGroup is null) return;

        var rule = SelectedRule;
        var sourceGroup = Groups.FirstOrDefault(g => g.Rules.Contains(rule));
        var targetGroup = MoveTargetGroup;
        if (sourceGroup is null || ReferenceEquals(sourceGroup, targetGroup)) return;

        _isSyncing = true;
        try
        {
            sourceGroup.Rules.Remove(rule);
            UpdateGroupSequences(sourceGroup);
            targetGroup.Rules.Add(rule);
            UpdateGroupSequences(targetGroup);
            RebuildFlatRules();
        }
        finally
        {
            _isSyncing = false;
        }

        SaveGroups();
        Status = $"Rule \"{rule.Name}\" moved to group \"{targetGroup.Name}\"";
    }

    [RelayCommand]
    private void LaunchUrl()
    {
        var dialog = new RuleTesterView(_settingsService, "Test URL", "Enter URL to test routing:");
        dialog.ShowDialog();
        var url = dialog.Result;
        if (string.IsNullOrWhiteSpace(url)) return;

        var settings = _settingsService.LoadSettings();
        var interceptor = new UrlInterceptorService(_ruleService, _defaultBrowserService, _browserProvider, _launchers);
        var result = interceptor.TryRoute(url, settings.FallbackBrowserPath);
        if (result.Type == RouteResultType.Forwarded)
        {
            Status = $"Routed via {result.BrowserDisplayName}: {url}";
            if (settings.ShowPushNotifications)
            {
                var msg = string.IsNullOrEmpty(result.RuleName) ? $"Routed via {result.BrowserDisplayName}:\n{url}" : $"Routed via {result.BrowserDisplayName} ({result.RuleName}):\n{url}";
                _notificationService.Show("AutoBrowser", msg);
            }
        }
        else if (result.Type == RouteResultType.Dropped)
        {
            Status = $"Dropped: {url}";
            if (settings.ShowPushNotifications)
            {
                var msg = string.IsNullOrEmpty(result.RuleName) ? $"URL dropped by matching rule:\n{url}" : $"URL dropped by matching rule ({result.RuleName}):\n{url}";
                _notificationService.Show("AutoBrowser", msg);
            }
        }
        else
        {
            Status = $"No match: {url}";
            if (settings.ShowPushNotifications)
            {
                _notificationService.Show("AutoBrowser", $"No rule matched and no fallback browser configured.\n{url}");
            }
        }
    }

    [RelayCommand]
    private async Task CheckForUpdateAsync()
    {
        if (IsCheckingUpdate || IsDownloadingUpdate) return;
        IsCheckingUpdate = true;
        UpdateStatus = "Checking for updates...";
        Status = UpdateStatus;
        Log.Information("Manual update check starting");

        try
        {
            var release = await _updateService.CheckForUpdateAsync();
            if (release is null)
            {
                UpdateStatus = "No release info available (no releases or offline).";
                Status = UpdateStatus;
                Log.Debug("Manual update check: no release info");
                return;
            }

            if (!release.IsNewer)
            {
                UpdateStatus = $"You're up to date (v{release.Version}).";
                Status = UpdateStatus;
                Log.Debug("Manual update check: up to date (v{Version})", release.Version);
                return;
            }

            Log.Debug("Manual update check: v{Version} available", release.Version);
            await ShowUpdateDialogAsync(release);
        }
        catch (Exception ex)
        {
            UpdateStatus = $"Update failed: {ex.Message}";
            Status = UpdateStatus;
            Log.Error(ex, "Manual update check failed");
        }
        finally
        {
            IsCheckingUpdate = false;
            IsDownloadingUpdate = false;
        }
    }

    private async Task ShowUpdateDialogAsync(ReleaseInfo release)
    {
        var dialog = new Wpf.Ui.Controls.MessageBox
        {
            Title = "Update Available",
            Content = $"Version {release.Version} is available.\n\nCurrent: {typeof(UpdateService).Assembly.GetName().Version}\n\nDownload and install?",
            PrimaryButtonText = "Yes",
            SecondaryButtonText = "No",
            Width = 500,
            MinWidth = 500
        };
        dialog.Owner = Application.Current.MainWindow;
        var result = await dialog.ShowDialogAsync();
        if (Application.Current.MainWindow != null && Application.Current.MainWindow.IsLoaded)
        {
            Application.Current.MainWindow.Focus();
        }

        Log.Information("Update dialog result: {Result} for v{Version}", result, release.Version);
        if (result != Wpf.Ui.Controls.MessageBoxResult.Primary) return;

        IsDownloadingUpdate = true;
        UpdateStatus = "Downloading update...";
        Status = UpdateStatus;

        var progress = new Progress<double>(p =>
        {
            var pct = (int)(p * 100);
            UpdateStatus = $"Downloading... {pct}%";
            Status = UpdateStatus;
        });

        await _updateService.DownloadAndUpdateAsync(release, progress);
    }
}
