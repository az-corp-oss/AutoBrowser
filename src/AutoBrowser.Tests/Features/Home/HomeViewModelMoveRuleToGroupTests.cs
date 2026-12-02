using System.Collections.ObjectModel;
using AutoBrowser.Models;
using AutoBrowser.Services;
using AutoBrowser.ViewModels;
using Moq;

namespace AutoBrowser.Tests.ViewModels;

public class HomeViewModelMoveRuleToGroupTests
{
    private readonly Mock<IRuleService> _ruleService = new();
    private readonly Mock<IDialogService> _dialogService = new();

    public HomeViewModelMoveRuleToGroupTests()
    {
        _ruleService.Setup(x => x.SaveGroups(It.IsAny<List<RuleGroup>>()));
        _dialogService.Setup(x => x.ShowAddRuleDialog()).Returns((RoutingRule?)null);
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
    public void MoveRuleToGroupCommand_MovesSelectedRuleToTargetGroup()
    {
        var work = CreateGroup("Work", 1);
        var personal = CreateGroup("Personal", 2);
        var moved = new RoutingRule { Name = "GitHub", UrlPattern = "github.com", Sequence = 1 };
        var kept = new RoutingRule { Name = "Docs", UrlPattern = "docs.com", Sequence = 2 };
        var existing = new RoutingRule { Name = "News", UrlPattern = "news.com", Sequence = 1 };
        work.Rules.Add(moved);
        work.Rules.Add(kept);
        personal.Rules.Add(existing);

        var vm = CreateViewModel(work, personal);
        vm.SelectedRule = moved;
        vm.MoveTargetGroup = personal;

        vm.MoveRuleToGroupCommand.Execute(null);

        Assert.DoesNotContain(moved, work.Rules);
        Assert.Contains(moved, personal.Rules);
        Assert.Equal(new[] { kept }, work.Rules);
        Assert.Equal(new[] { existing, moved }, personal.Rules);
        Assert.Equal(new[] { kept, existing, moved }, vm.Rules);
        Assert.Equal(1, kept.Sequence);
        Assert.Equal(1, existing.Sequence);
        Assert.Equal(2, moved.Sequence);
    }

    [Fact]
    public void MoveRuleToGroupCommand_CanExecute_RequiresSelectedRuleAndDifferentTargetGroup()
    {
        var work = CreateGroup("Work", 1);
        var personal = CreateGroup("Personal", 2);
        var rule = new RoutingRule { Name = "GitHub", UrlPattern = "github.com" };
        work.Rules.Add(rule);

        var vm = CreateViewModel(work, personal);

        Assert.False(vm.MoveRuleToGroupCommand.CanExecute(null));

        vm.MoveTargetGroup = personal;
        Assert.False(vm.MoveRuleToGroupCommand.CanExecute(null));

        vm.SelectedRule = rule;
        Assert.True(vm.MoveRuleToGroupCommand.CanExecute(null));

        vm.MoveTargetGroup = work;
        Assert.False(vm.MoveRuleToGroupCommand.CanExecute(null));
    }

    [Fact]
    public void MoveRuleToGroupCommand_SameGroupAsSource_LeavesRuleUnchanged()
    {
        var work = CreateGroup("Work", 1);
        var personal = CreateGroup("Personal", 2);
        var rule = new RoutingRule { Name = "GitHub", UrlPattern = "github.com", Sequence = 1 };
        work.Rules.Add(rule);

        var vm = CreateViewModel(work, personal);
        vm.SelectedRule = rule;
        vm.MoveTargetGroup = work;
        var statusBefore = vm.Status;

        vm.MoveRuleToGroupCommand.Execute(null);

        Assert.Equal(new[] { rule }, work.Rules);
        Assert.Empty(personal.Rules);
        Assert.Equal(statusBefore, vm.Status);
    }

    [Fact]
    public void MoveRuleToGroupCommand_WithoutSelectedRule_DoesNothing()
    {
        var work = CreateGroup("Work", 1);
        var personal = CreateGroup("Personal", 2);
        var rule = new RoutingRule { Name = "GitHub", UrlPattern = "github.com" };
        work.Rules.Add(rule);

        var vm = CreateViewModel(work, personal);
        vm.MoveTargetGroup = personal;

        vm.MoveRuleToGroupCommand.Execute(null);

        Assert.Equal(new[] { rule }, work.Rules);
        Assert.Empty(personal.Rules);
    }

    [Fact]
    public void MoveRuleToGroupCommand_IntoEmptyGroup_AssignsSequenceOne()
    {
        var work = CreateGroup("Work", 1);
        var personal = CreateGroup("Personal", 2);
        var rule = new RoutingRule { Name = "GitHub", UrlPattern = "github.com", Sequence = 3 };
        work.Rules.Add(rule);

        var vm = CreateViewModel(work, personal);
        vm.SelectedRule = rule;
        vm.MoveTargetGroup = personal;

        vm.MoveRuleToGroupCommand.Execute(null);

        Assert.Equal(new[] { rule }, personal.Rules);
        Assert.Equal(1, rule.Sequence);
        Assert.Empty(work.Rules);
    }

    [Fact]
    public void MoveRuleToGroupCommand_SavesGroupsAndUpdatesStatus()
    {
        var work = CreateGroup("Work", 1);
        var personal = CreateGroup("Personal", 2);
        var rule = new RoutingRule { Name = "GitHub", UrlPattern = "github.com" };
        work.Rules.Add(rule);

        var vm = CreateViewModel(work, personal);
        vm.SelectedRule = rule;
        vm.MoveTargetGroup = personal;
        _ruleService.Invocations.Clear();

        vm.MoveRuleToGroupCommand.Execute(null);

        _ruleService.Verify(x => x.SaveGroups(It.IsAny<List<RuleGroup>>()), Times.AtLeastOnce);
        Assert.Contains("Personal", vm.Status);
        Assert.Equal(rule, vm.SelectedRule);
    }
}
