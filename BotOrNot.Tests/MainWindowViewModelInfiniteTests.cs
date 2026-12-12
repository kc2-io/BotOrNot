using System.Reactive.Threading.Tasks;
using BotOrNot.Avalonia.Services;
using BotOrNot.Avalonia.ViewModels;
using BotOrNot.Core.Models;
using BotOrNot.Core.Services;

namespace BotOrNot.Tests;

[TestFixture]
public class MainWindowViewModelInfiniteTests
{
    private string _settingsPath = null!;

    [SetUp]
    public void SetUp() =>
        _settingsPath = Path.Combine(Path.GetTempPath(), $"botornot-infinite-{Guid.NewGuid():N}.json");

    [TearDown]
    public void TearDown() => File.Delete(_settingsPath);

    private static PlayerRow Human(string name, bool infinite = false, bool owner = false, string? infiniteTime = null)
        => new()
        {
            StableId = $"id-{name}",
            Id = $"id-{name}",
            Name = name,
            Platform = "WIN",
            Bot = "false",
            IsReplayOwner = owner,
            IsInfinite = infinite,
            InfiniteTime = infiniteTime
        };

    private static ReplayData BuildData(params PlayerRow[] players) => new()
    {
        Players = players.ToList(),
        OwnerName = players.FirstOrDefault(player => player.IsReplayOwner)?.Name ?? "Owner",
        OwnerKills = 0,
        Metadata = new ReplayMetadata { FileName = "test.replay" }
    };

    [Test]
    public async Task PlayersSeenHeader_CountsInfinitesOnlyWhenPresent()
    {
        var viewModel = CreateViewModel(BuildData(
            Human("Owner", owner: true),
            Human("Alice", infinite: true),
            Human("Bob", infinite: true),
            Human("Carol")));
        await viewModel.LoadReplayCommand.Execute("test.replay").ToTask();

        Assert.That(viewModel.PlayersSeenHeader,
            Is.EqualTo("Players Seen (4) - 4 Players, 0 Bots, 2 Infinites | 4 PC"));

        var single = CreateViewModel(BuildData(Human("Owner", owner: true), Human("Alice", infinite: true)));
        await single.LoadReplayCommand.Execute("test.replay").ToTask();
        Assert.That(single.PlayersSeenHeader, Is.EqualTo("Players Seen (2) - 2 Players, 0 Bots, 1 Infinite | 2 PC"));

        var none = CreateViewModel(BuildData(Human("Owner", owner: true), Human("Carol")));
        await none.LoadReplayCommand.Execute("test.replay").ToTask();
        Assert.That(none.PlayersSeenHeader, Is.EqualTo("Players Seen (2) - 2 Players, 0 Bots | 2 PC"),
            "Replays without Infinites keep the pre-Infinite header.");
    }

    [Test]
    public async Task InfinitePlayers_KeepTheirFlagInThePlayersGrid()
    {
        var viewModel = CreateViewModel(BuildData(
            Human("Owner", owner: true),
            Human("Alice", infinite: true, infiniteTime: "05:15"),
            Human("Carol")));
        await viewModel.LoadReplayCommand.Execute("test.replay").ToTask();

        var rows = viewModel.Players.ToDictionary(player => player.Name!);
        Assert.Multiple(() =>
        {
            Assert.That(rows["Alice"].IsInfinite, Is.True);
            Assert.That(rows["Alice"].InfiniteDisplay, Is.EqualTo("∞"));
            Assert.That(rows["Alice"].InfiniteTooltip, Does.Contain("05:15"));
            Assert.That(rows["Carol"].IsInfinite, Is.False);
            Assert.That(rows["Carol"].InfiniteDisplay, Is.Empty);
            Assert.That(rows["Carol"].InfiniteTooltip, Is.Null);
            Assert.That(viewModel.OwnerIsInfinite, Is.False);
        });
    }

    [Test]
    public async Task OwnerWhoIsAnInfinite_IsShownInTheGridAndTheSummaryBar()
    {
        var viewModel = CreateViewModel(BuildData(
            Human("Owner", infinite: true, owner: true, infiniteTime: "00:02"),
            Human("Carol")));
        await viewModel.LoadReplayCommand.Execute("test.replay").ToTask();

        Assert.Multiple(() =>
        {
            Assert.That(viewModel.OwnerIsInfinite, Is.True);
            Assert.That(viewModel.OwnerInfiniteTooltip, Does.Contain("00:02"));
            Assert.That(viewModel.Players.Single(player => player.IsReplayOwner).IsInfinite, Is.True);
        });
    }

    [Test]
    public async Task OwnerInfiniteState_IsClearedWhenAnotherReplayLoads()
    {
        var service = new SequenceReplayService(
            BuildData(Human("Owner", infinite: true, owner: true)),
            BuildData(Human("Owner", owner: true)));
        var viewModel = new MainWindowViewModel(
            replayService: service,
            themeService: new ThemeService(new SettingsService(_settingsPath)));

        await viewModel.LoadReplayCommand.Execute("first.replay").ToTask();
        Assert.That(viewModel.OwnerIsInfinite, Is.True);

        await viewModel.LoadReplayCommand.Execute("second.replay").ToTask();
        Assert.Multiple(() =>
        {
            Assert.That(viewModel.OwnerIsInfinite, Is.False);
            Assert.That(viewModel.OwnerInfiniteTooltip, Is.Null);
        });
    }

    [Test]
    public async Task FilterKeyword_NarrowsTheGridToInfinites()
    {
        var viewModel = CreateViewModel(BuildData(
            Human("Owner", owner: true),
            Human("Alice", infinite: true),
            Human("Carol")));
        await viewModel.LoadReplayCommand.Execute("test.replay").ToTask();

        viewModel.FilterText = "infinite";

        Assert.That(viewModel.Players.Select(player => player.Name), Is.EqualTo(new[] { "Alice" }));
    }

    private MainWindowViewModel CreateViewModel(ReplayData data) => new(
        replayService: new SequenceReplayService(data),
        themeService: new ThemeService(new SettingsService(_settingsPath)));

    private sealed class SequenceReplayService(params ReplayData[] replays) : IReplayService
    {
        private int _next;

        public Task<ReplayData> LoadReplayAsync(string path, CancellationToken cancellationToken = default) =>
            Task.FromResult(replays[Math.Min(_next++, replays.Length - 1)]);
    }
}
