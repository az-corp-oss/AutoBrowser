using System.Collections.ObjectModel;
using AutoBrowser.Models;
using AutoBrowser.Services;
using AutoBrowser.ViewModels;
using Moq;

namespace AutoBrowser.Tests.ViewModels;

public class HomeViewModelGroupTests
{
    private readonly Mock<IRuleService> _ruleService = new();
    private readonly Mock<IDialogService> _dialogService = new();

    public HomeViewModelGroupTests()
    {
        _ruleService.Setup(x => x.SaveGroups(It.IsAny<List<RuleGroup>>()));
        _dialogService.Setup(x => x.ShowAddRuleDialog()).Returns((RoutingRule?)null);
        _dialogService.Setup(x => x.ShowAddGroupDialog()).Returns((string?)null);
        _dialogService.Setup(x => x.ShowRenameGroupDialog(It.IsAny<string>())).Returns((string?)null);
        _dialogService.Setup(x => x.ShowDeleteGroupDialogAsync(It.IsAny<string>(), It.IsAny<int>())).ReturnsAsync(false);
    }

    private HomeViewModel CreateViewModel(params RuleGroup[] groups)
    {
        _ruleService.Setup(x => x.LoadGroups()).Returns(groups.ToList());
        return new HomeViewModel(
            _ruleService.Object,
            new Mock<IDefaultBrowserService>().Object,
            new Mock<ISettingsService>().Object,
            _dialogService.Object,
            new UpdateService(),
            new Mock<IBrowserProvider>().Object,
            new Mock<INotificationService>().Object,
            new List<IBrowserLauncher>());
    }

    private static RuleGroup CreateGroup(string name, int sequence) => new()
    {
        Id = sequence.ToString(),
        Name = name,
        IsEnabled = true,
        Sequence = sequence,
        Rules = new ObservableCollection<RoutingRule>()
    };

    [Fact]
    public void AddGroupCommand_AddsGroupWithNextSequence_ActivatesAndSaves()
    {
        var work = CreateGroup("Work", 1);
        var personal = CreateGroup("Personal", 2);
        _dialogService.Setup(x => x.ShowAddGroupDialog()).Returns("  New Group  ");
        var vm = CreateViewModel(work, personal);
        _ruleService.Invocations.Clear();

        vm.AddGroupCommand.Execute(null);

        var added = Assert.Single(vm.Groups, g => g.Name == "New Group");
        Assert.Equal(3, added.Sequence);
        Assert.True(added.IsEnabled);
        Assert.False(string.IsNullOrEmpty(added.Id));
        Assert.Empty(added.Rules);
        Assert.Same(added, vm.ActiveGroup);
        Assert.Contains("New Group", vm.Status);
        _ruleService.Verify(x => x.SaveGroups(It.IsAny<List<RuleGroup>>()), Times.AtLeastOnce);
    }

    [Fact]
    public void AddGroupCommand_IntoEmptyList_AssignsSequenceOne()
    {
        _dialogService.Setup(x => x.ShowAddGroupDialog()).Returns("First");
        var vm = CreateViewModel();

        vm.AddGroupCommand.Execute(null);

        var added = Assert.Single(vm.Groups);
        Assert.Equal(1, added.Sequence);
        Assert.Same(added, vm.ActiveGroup);
    }

    [Fact]
    public void AddGroupCommand_Cancelled_DoesNothing()
    {
        var work = CreateGroup("Work", 1);
        var vm = CreateViewModel(work);
        var statusBefore = vm.Status;
        _ruleService.Invocations.Clear();

        vm.AddGroupCommand.Execute(null);

        Assert.Single(vm.Groups);
        Assert.Same(work, vm.ActiveGroup);
        Assert.Equal(statusBefore, vm.Status);
        _ruleService.Verify(x => x.SaveGroups(It.IsAny<List<RuleGroup>>()), Times.Never);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void AddGroupCommand_EmptyName_DoesNothing(string name)
    {
        var work = CreateGroup("Work", 1);
        _dialogService.Setup(x => x.ShowAddGroupDialog()).Returns(name);
        var vm = CreateViewModel(work);
        _ruleService.Invocations.Clear();

        vm.AddGroupCommand.Execute(null);

        Assert.Single(vm.Groups);
        _ruleService.Verify(x => x.SaveGroups(It.IsAny<List<RuleGroup>>()), Times.Never);
    }

    [Fact]
    public void AddGroupCommand_DuplicateName_DoesNotAddGroup()
    {
        var work = CreateGroup("Work", 1);
        _dialogService.Setup(x => x.ShowAddGroupDialog()).Returns("work");
        var vm = CreateViewModel(work);
        _ruleService.Invocations.Clear();

        vm.AddGroupCommand.Execute(null);

        Assert.Single(vm.Groups);
        Assert.Contains("already exists", vm.Status);
        _ruleService.Verify(x => x.SaveGroups(It.IsAny<List<RuleGroup>>()), Times.Never);
    }

    [Fact]
    public void AddGroupCommand_NewGroupIsAvailableAsMoveTarget()
    {
        var work = CreateGroup("Work", 1);
        var rule = new RoutingRule { Name = "GitHub", UrlPattern = "github.com" };
        work.Rules.Add(rule);
        _dialogService.Setup(x => x.ShowAddGroupDialog()).Returns("Personal");
        var vm = CreateViewModel(work);

        vm.AddGroupCommand.Execute(null);
        vm.SelectedRule = rule;
        vm.MoveTargetGroup = vm.Groups.Single(g => g.Name == "Personal");

        Assert.True(vm.MoveRuleToGroupCommand.CanExecute(null));
    }

    [Fact]
    public void EditGroupCommand_RenamesActiveGroupAndSaves()
    {
        var work = CreateGroup("Work", 1);
        var personal = CreateGroup("Personal", 2);
        _dialogService.Setup(x => x.ShowRenameGroupDialog("Work")).Returns("  Office  ");
        var vm = CreateViewModel(work, personal);
        vm.ActiveGroup = work;
        _ruleService.Invocations.Clear();

        vm.EditGroupCommand.Execute(null);

        Assert.Equal("Office", work.Name);
        Assert.Contains("Office", vm.Status);
        _ruleService.Verify(x => x.SaveGroups(It.IsAny<List<RuleGroup>>()), Times.AtLeastOnce);
    }

    [Fact]
    public void EditGroupCommand_Cancelled_DoesNotRename()
    {
        var work = CreateGroup("Work", 1);
        var vm = CreateViewModel(work);

        vm.EditGroupCommand.Execute(null);

        Assert.Equal("Work", work.Name);
    }

    [Fact]
    public void EditGroupCommand_EmptyName_DoesNotRename()
    {
        var work = CreateGroup("Work", 1);
        _dialogService.Setup(x => x.ShowRenameGroupDialog("Work")).Returns("   ");
        var vm = CreateViewModel(work);

        vm.EditGroupCommand.Execute(null);

        Assert.Equal("Work", work.Name);
    }

    [Fact]
    public void EditGroupCommand_DuplicateName_DoesNotRename()
    {
        var work = CreateGroup("Work", 1);
        var personal = CreateGroup("Personal", 2);
        _dialogService.Setup(x => x.ShowRenameGroupDialog("Work")).Returns("personal");
        var vm = CreateViewModel(work, personal);
        vm.ActiveGroup = work;

        vm.EditGroupCommand.Execute(null);

        Assert.Equal("Work", work.Name);
        Assert.Contains("already exists", vm.Status);
    }

    [Fact]
    public void EditAndDeleteGroupCommands_WithoutGroups_CannotExecute()
    {
        var vm = CreateViewModel();

        Assert.False(vm.EditGroupCommand.CanExecute(null));
        Assert.False(vm.DeleteGroupCommand.CanExecute(null));
    }

    [Fact]
    public async Task DeleteGroupCommand_RemovesGroupAndItsRules()
    {
        var work = CreateGroup("Work", 1);
        var personal = CreateGroup("Personal", 2);
        var github = new RoutingRule { Name = "GitHub", UrlPattern = "github.com", Sequence = 1 };
        var docs = new RoutingRule { Name = "Docs", UrlPattern = "docs.com", Sequence = 2 };
        work.Rules.Add(github);
        work.Rules.Add(docs);
        _dialogService.Setup(x => x.ShowDeleteGroupDialogAsync("Work", 2)).ReturnsAsync(true);
        var vm = CreateViewModel(work, personal);
        vm.ActiveGroup = work;
        _ruleService.Invocations.Clear();

        await vm.DeleteGroupCommand.ExecuteAsync(null);

        Assert.DoesNotContain(work, vm.Groups);
        Assert.DoesNotContain(github, vm.Rules);
        Assert.DoesNotContain(docs, vm.Rules);
        Assert.Equal(personal.Rules, vm.Rules);
        Assert.Same(personal, vm.ActiveGroup);
        Assert.Contains("Work", vm.Status);
        _ruleService.Verify(x => x.SaveGroups(It.IsAny<List<RuleGroup>>()), Times.AtLeastOnce);
    }

    [Fact]
    public async Task DeleteGroupCommand_Declined_DoesNothing()
    {
        var work = CreateGroup("Work", 1);
        var personal = CreateGroup("Personal", 2);
        var rule = new RoutingRule { Name = "GitHub", UrlPattern = "github.com" };
        personal.Rules.Add(rule);
        var vm = CreateViewModel(work, personal);
        vm.ActiveGroup = personal;
        _ruleService.Invocations.Clear();

        await vm.DeleteGroupCommand.ExecuteAsync(null);

        Assert.Contains(personal, vm.Groups);
        Assert.Contains(rule, vm.Rules);
        Assert.Same(personal, vm.ActiveGroup);
        _ruleService.Verify(x => x.SaveGroups(It.IsAny<List<RuleGroup>>()), Times.Never);
    }

    [Fact]
    public async Task DeleteGroupCommand_LastGroup_CannotExecute()
    {
        var work = CreateGroup("Work", 1);
        var vm = CreateViewModel(work);

        Assert.False(vm.DeleteGroupCommand.CanExecute(null));

        await vm.DeleteGroupCommand.ExecuteAsync(null);

        Assert.Single(vm.Groups);
        _dialogService.Verify(x => x.ShowDeleteGroupDialogAsync(It.IsAny<string>(), It.IsAny<int>()), Times.Never);
    }

    [Fact]
    public async Task DeleteGroupCommand_ClearsMoveTargetGroup_WhenItWasDeleted()
    {
        var work = CreateGroup("Work", 1);
        var personal = CreateGroup("Personal", 2);
        var rule = new RoutingRule { Name = "GitHub", UrlPattern = "github.com" };
        work.Rules.Add(rule);
        _dialogService.Setup(x => x.ShowDeleteGroupDialogAsync("Personal", 0)).ReturnsAsync(true);
        var vm = CreateViewModel(work, personal);
        vm.SelectedRule = rule;
        vm.MoveTargetGroup = personal;
        Assert.True(vm.MoveRuleToGroupCommand.CanExecute(null));
        vm.ActiveGroup = personal;

        await vm.DeleteGroupCommand.ExecuteAsync(null);

        Assert.Null(vm.MoveTargetGroup);
        Assert.False(vm.MoveRuleToGroupCommand.CanExecute(null));
    }
}
