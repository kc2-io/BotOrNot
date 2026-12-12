using System.Reactive.Linq;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using BotOrNot.Avalonia.Services;
using BotOrNot.Avalonia.ViewModels;
using BotOrNot.Avalonia.Views;
using BotOrNot.Core.Models;
using BotOrNot.Core.Services;
using BotOrNot.UITests.Helpers;

namespace BotOrNot.UITests.Tests;

[TestFixture]
public sealed class MatchInfiniteColumnTests
{
    private const string InfiniteSymbol = "∞";
    private string _settingsPath = null!;

    [SetUp]
    public void SetUp() =>
        _settingsPath = Path.Combine(Path.GetTempPath(), $"botornot-infinite-ui-{Guid.NewGuid():N}.json");

    [TearDown]
    public void TearDown() => File.Delete(_settingsPath);

    [AvaloniaTest]
    public async Task InfiniteColumn_IsShownInEveryPlayerViewIncludingTheOwner()
    {
        var viewModel = CreateViewModel(InfiniteReplay(ownerIsInfinite: true));
        await viewModel.LoadReplayCommand.Execute("infinite.replay").FirstAsync();
        var view = new MatchView { DataContext = viewModel };
        var window = new Window { Content = view, Width = 1500, Height = 1000 };
        try
        {
            window.Show();
            Render(window);

            var ownerGrid = view.FindControl<DataGrid>("OwnerEliminationsGrid")!;
            var squadGrid = view.FindControl<DataGrid>("SquadGrid")!;
            var playersGrid = view.FindControl<DataGrid>("PlayersGrid")!;

            Assert.Multiple(() =>
            {
                foreach (var grid in new[] { ownerGrid, squadGrid, playersGrid })
                {
                    var column = grid.Columns.SingleOrDefault(candidate => Equals(candidate.Header, "Infinite"));
                    Assert.That(column, Is.Not.Null, $"{grid.Name} needs an Infinite column.");
                    Assert.That(column!.IsVisible, Is.True, $"{grid.Name} shows the Infinite column by default.");
                }

                Assert.That(InfiniteNames(playersGrid), Is.EquivalentTo(new[] { "Recorder", "Teammate", "Arrival" }),
                    "The recorder's own row is marked like every other Infinite.");
                Assert.That(InfiniteNames(ownerGrid), Is.EqualTo(new[] { "Arrival" }));
                Assert.That(InfiniteNames(squadGrid), Is.EqualTo(new[] { "Teammate" }));
                Assert.That(viewModel.OwnerIsInfinite, Is.True);
                Assert.That(viewModel.PlayersSeenHeader, Does.Contain("3 Infinites"));
            });

            var ownerPill = view.GetVisualDescendants()
                .OfType<TextBlock>()
                .Single(textBlock => textBlock.Text == $"{InfiniteSymbol} Infinite");
            Assert.That(ownerPill.IsEffectivelyVisible, Is.True);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTest]
    public async Task OwnerPill_IsHiddenWhenTheRecorderIsNotAnInfinite()
    {
        var viewModel = CreateViewModel(InfiniteReplay(ownerIsInfinite: false));
        await viewModel.LoadReplayCommand.Execute("infinite.replay").FirstAsync();
        var view = new MatchView { DataContext = viewModel };
        var window = new Window { Content = view, Width = 1500, Height = 1000 };
        try
        {
            window.Show();
            Render(window);

            var ownerPill = view.GetVisualDescendants()
                .OfType<TextBlock>()
                .Single(textBlock => textBlock.Text == $"{InfiniteSymbol} Infinite");
            Assert.Multiple(() =>
            {
                Assert.That(ownerPill.IsEffectivelyVisible, Is.False);
                Assert.That(InfiniteNames(view.FindControl<DataGrid>("PlayersGrid")!),
                    Is.EquivalentTo(new[] { "Teammate", "Arrival" }));
            });
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaTest]
    public async Task InfiniteColumn_SortsAndExportsWithThePlayersGrid()
    {
        var viewModel = CreateViewModel(InfiniteReplay(ownerIsInfinite: false));
        await viewModel.LoadReplayCommand.Execute("infinite.replay").FirstAsync();
        var view = new MatchView { DataContext = viewModel };
        var window = new Window { Content = view, Width = 1500, Height = 1000 };
        try
        {
            window.Show();
            Render(window);
            var playersGrid = view.FindControl<DataGrid>("PlayersGrid")!;

            var columns = MatchView.GetVisibleCsvColumns(playersGrid)
                .Where(column => column.Header is "Name" or "Infinite")
                .ToList();
            Assert.That(columns.Select(column => column.Header), Is.EqualTo(new[] { "Name", "Infinite" }));
            Assert.That(
                CsvExportService.GenerateCsv(
                    viewModel.Players.OrderBy(player => player.Name, StringComparer.Ordinal), columns),
                Is.EqualTo(
                    $"Name,Infinite{Environment.NewLine}" +
                    $"Arrival,Yes{Environment.NewLine}" +
                    $"Opponent,No{Environment.NewLine}" +
                    $"Recorder,No{Environment.NewLine}" +
                    $"Teammate,Yes{Environment.NewLine}"));

            DataGridTestHelper.ClickColumnHeader(window, playersGrid, "Infinite");
            var firstClick = DataGridTestHelper.GetDisplayedValues(playersGrid, player => player.InfiniteDisplay);
            DataGridTestHelper.ClickColumnHeader(window, playersGrid, "Infinite");
            var secondClick = DataGridTestHelper.GetDisplayedValues(playersGrid, player => player.InfiniteDisplay);

            Assert.Multiple(() =>
            {
                Assert.That(firstClick, Is.EqualTo(new[] { InfiniteSymbol, InfiniteSymbol, "", "" }),
                    "The first click brings the Infinites to the top.");
                Assert.That(secondClick, Is.EqualTo(new[] { "", "", InfiniteSymbol, InfiniteSymbol }));
            });
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>Names of the rows whose rendered Infinite cell shows the marker.</summary>
    private static List<string?> InfiniteNames(DataGrid grid) =>
        grid.GetVisualDescendants()
            .OfType<TextBlock>()
            .Where(textBlock => textBlock.Text == InfiniteSymbol && textBlock.IsEffectivelyVisible)
            .Select(textBlock => textBlock.DataContext switch
            {
                PlayerRow player => player.Name,
                SquadMemberSummary member => member.Name,
                _ => null
            })
            .ToList();

    private static ReplayData InfiniteReplay(bool ownerIsInfinite)
    {
        var arrival = Player("arrival-id", "Arrival", 103, infinite: true);
        return new ReplayData
        {
            OwnerId = "owner-id",
            OwnerName = "Recorder",
            OwnerTeamIndex = 3,
            OwnerKills = 1,
            Metadata = new ReplayMetadata { FileName = "infinite.replay", Playlist = "Playlist_DefaultDuo" },
            Players =
            [
                Player("owner-id", "Recorder", 3, infinite: ownerIsInfinite, isOwner: true),
                Player("mate-id", "Teammate", 3, infinite: true),
                arrival,
                Player("enemy-id", "Opponent", 4)
            ],
            OwnerEliminations = [Player("arrival-id", "Arrival", 103, infinite: true)]
        };
    }

    private static PlayerRow Player(string id, string name, int team, bool infinite = false, bool isOwner = false) => new()
    {
        StableId = id,
        Id = id,
        Name = name,
        Bot = "false",
        TeamIndex = team.ToString(),
        TeamIndexValue = team,
        IsReplayOwner = isOwner,
        IsInfinite = infinite,
        InfiniteTime = infinite ? "05:15" : null
    };

    private MainWindowViewModel CreateViewModel(ReplayData replay) => new(
        replayService: new FixedReplayService(replay),
        themeService: new ThemeService(new SettingsService(_settingsPath)));

    private static void Render(Window window)
    {
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private sealed class FixedReplayService(ReplayData replay) : IReplayService
    {
        public Task<ReplayData> LoadReplayAsync(
            string path,
            CancellationToken cancellationToken = default) => Task.FromResult(replay);
    }
}
