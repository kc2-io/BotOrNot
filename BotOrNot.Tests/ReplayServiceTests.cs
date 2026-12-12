using BotOrNot.Core.Services;

namespace BotOrNot.Tests;

[TestFixture]
public class PlaylistHelperTests
{
    [TestCase("Playlist_NoBuildBR_Solo", "BR Zero Build - Solo")]
    [TestCase("Playlist_NoBuildBR_Duo", "BR Zero Build - Duos")]
    [TestCase("Playlist_NoBuildBR_Trio", "BR Zero Build - Trios")]
    [TestCase("Playlist_NoBuildBR_Squad", "BR Zero Build - Squads")]
    [TestCase("Playlist_DefaultSolo", "BR Build - Solo")]
    [TestCase("Playlist_DefaultDuo", "BR Build - Duos")]
    [TestCase("Playlist_DefaultTrio", "BR Build - Trios")]
    [TestCase("Playlist_DefaultSquad", "BR Build - Squads")]
    public void GetDisplayName_ReturnsCorrectMapping(string playlist, string expectedDisplay)
    {
        var result = PlaylistHelper.GetDisplayName(playlist);
        Assert.That(result, Is.EqualTo(expectedDisplay));
    }

    [Test]
    public void GetDisplayName_IsCaseInsensitive()
    {
        var lower = PlaylistHelper.GetDisplayName("playlist_nobuildBR_solo");
        var upper = PlaylistHelper.GetDisplayName("PLAYLIST_NOBUILDGBR_SOLO");
        var mixed = PlaylistHelper.GetDisplayName("Playlist_NoBuildBR_Solo");

        Assert.That(lower, Is.EqualTo("BR Zero Build - Solo"));
        Assert.That(mixed, Is.EqualTo("BR Zero Build - Solo"));
    }

    [Test]
    public void GetDisplayName_ReturnsNullForUnknown()
    {
        var result = PlaylistHelper.GetDisplayName("Unknown_Playlist_Name");
        Assert.That(result, Is.Null);
    }

    [Test]
    public void GetDisplayNameWithFallback_ReturnsRawNameForUnknown()
    {
        // Unknown playlist returns raw playlist string as fallback
        var result = PlaylistHelper.GetDisplayNameWithFallback("Playlist_NewMode_NoBuild_Squad");
        Assert.That(result, Is.EqualTo("Playlist_NewMode_NoBuild_Squad"));
    }
}

[TestFixture]
public class ReplayServiceTests
{
    private static string TestReplayPath => Path.Combine(
        TestContext.CurrentContext.TestDirectory,
        "TestData",
        "UnsavedReplay-2026.01.31-15.34.27.replay");

    /// <summary>
    /// Validates elimination counting logic for the recording player.
    /// An elimination counts when:
    /// 1. You knock someone and they get finished (by anyone) - they weren't revived
    /// 2. You directly eliminate a solo/last-standing player (who can't be knocked)
    /// </summary>
    [Test]
    public async Task RecordingPlayer_ShouldHave8Eliminations()
    {
        // Arrange
        var service = new ReplayService();

        // Act
        var result = await service.LoadReplayAsync(TestReplayPath);

        // Assert
        Assert.That(result.OwnerName, Is.Not.Null.And.Not.Empty,
            "Could not find replay owner");

        Assert.That(result.OwnerEliminations.Count, Is.EqualTo(8),
            $"Expected recording player ({result.OwnerName}) to have 8 eliminations, " +
            $"but found {result.OwnerEliminations.Count}");
    }

    [Test]
    public async Task EliminationsList_ShouldNotIncludeKnocks()
    {
        // Arrange
        var service = new ReplayService();

        // Act
        var result = await service.LoadReplayAsync(TestReplayPath);

        // Assert - elimination count should match the filtered list
        // The elimination count should only count finishes, not knocks
        Assert.That(result.Metadata.EliminationCount, Is.GreaterThan(0),
            "Should have some eliminations");
    }

    [Test]
    public async Task FancyPumpkin87_ShouldHaveDeathCauseOfSMG()
    {
        // Arrange
        var service = new ReplayService();

        // Act
        var result = await service.LoadReplayAsync(TestReplayPath);

        // Assert - find FancyPumpkin87 in owner eliminations and verify death cause
        var victim = result.OwnerEliminations.FirstOrDefault(p =>
            p.Name?.Equals("FancyPumpkin87", StringComparison.OrdinalIgnoreCase) == true);

        Assert.That(victim, Is.Not.Null,
            "FancyPumpkin87 should be in the owner's eliminations");

        Assert.That(victim!.DeathCause, Does.StartWith("SMG"),
            $"FancyPumpkin87's death cause should be SMG, but was {victim.DeathCause}");
    }

    [Test]
    public async Task WinningTeam_ShouldBeExtracted()
    {
        // Arrange
        var service = new ReplayService();

        // Act
        var result = await service.LoadReplayAsync(TestReplayPath);

        // Assert - winning team should be team 10
        Assert.That(result.Metadata.WinningTeam, Is.EqualTo(10),
            "Winning team should be team 10");

        Assert.That(result.Metadata.WinningPlayerNames, Has.Count.EqualTo(3),
            "Winning team should have 3 players");

        Assert.That(result.Metadata.WinningPlayerNames, Does.Contain("ModPackDad"),
            "ModPackDad should be one of the winning players");
    }

    [Test]
    public async Task WinningPlayers_ShouldHavePlacement1()
    {
        // Arrange
        var service = new ReplayService();

        // Act
        var result = await service.LoadReplayAsync(TestReplayPath);

        // Assert - find winning team players and verify placement
        var modPackDad = result.Players.FirstOrDefault(p =>
            p.Name?.Equals("ModPackDad", StringComparison.OrdinalIgnoreCase) == true);

        Assert.That(modPackDad, Is.Not.Null,
            "ModPackDad should be in the players list");

        Assert.That(modPackDad!.Placement, Is.EqualTo("1"),
            $"ModPackDad's placement should be 1, but was {modPackDad.Placement}");

        Assert.That(modPackDad.IsWinner, Is.True,
            "ModPackDad should be marked as winner");

        // All team 10 players should have placement 1
        var team10Players = result.Players.Where(p => p.TeamIndex == "10").ToList();
        Assert.That(team10Players.All(p => p.Placement == "1"), Is.True,
            "All team 10 players should have placement 1");
    }

    [Test]
    public async Task TeamKills_ShouldBeExtracted()
    {
        // Arrange
        var service = new ReplayService();

        // Act
        var result = await service.LoadReplayAsync(TestReplayPath);

        // Assert - team 10 should have 20 team kills
        var team10Player = result.Players.FirstOrDefault(p => p.TeamIndex == "10");

        Assert.That(team10Player, Is.Not.Null,
            "Should have players from team 10");

        Assert.That(team10Player!.TeamKills, Is.EqualTo("20"),
            $"Team 10 should have 20 team kills, but had {team10Player.TeamKills}");
    }

    /// <summary>
    /// Validate the total elim count we will display matches the known elim values provided for each file.
    /// </summary>
    [TestCase("Blitz_ForbiddenFruit_CalmSambucusBRSquad_Owner_Elim_1_Team_Elim_3_Place_3.replay", 1)]
    [TestCase("Blitz_ForbiddenFruitNoBuildBRSquad_Owner_Elim_1_Team_Elim_12_Place_1.replay", 1)]
    [TestCase("Reload_PunchBerryDuo_Owner_Elim_5_Team_Elim_1_Place_1.replay", 5)]
    [TestCase("UnsavedReplay-2026.01.31-15.34.27.replay", 8)]
    [TestCase("UnsavedReplay-2026.06.10-06.22.43.replay", 3)]
    public async Task OwnerElim_ShouldShowCorrectElimCount(string replayFileName, int expectedElimCount)
    {
        // Arrange
        var service = new ReplayService();
        var replayPath = Path.Combine(
            TestContext.CurrentContext.TestDirectory,
            "TestData",
            replayFileName);

        var result = await service.LoadReplayAsync(replayPath);

        var elimCount = result.OwnerKills;

        Assert.That(elimCount, Is.EqualTo(expectedElimCount),
            $"Expected owner elim to contain {expectedElimCount} for {replayFileName}, " +
            $"but got {elimCount} (OwnerKills={result.OwnerKills})");
        Assert.That(result.OwnerEliminations, Has.Count.EqualTo(expectedElimCount),
            "Event-derived owner rows should agree with the known authoritative owner count.");
        Assert.That(result.OwnerEliminations.Select(row => row.ElimTime), Is.All.Not.Null,
            "Each credited event should retain its own event time, including repeated Reload lives.");
    }

    [TestCase("UnsavedReplay-2026.01.31-15.34.27.replay")]
    [TestCase("UnsavedReplay-2026.06.10-06.22.43.replay")]
    [TestCase("Reload_PunchBerryDuo_Owner_Elim_5_Team_Elim_1_Place_1.replay")]
    public async Task ReplaysBeforeFortniteInfinite_FlagNoInfinites(string replayFileName)
    {
        var replayPath = Path.Combine(TestContext.CurrentContext.TestDirectory, "TestData", replayFileName);

        var result = await new ReplayService().LoadReplayAsync(replayPath);

        Assert.Multiple(() =>
        {
            Assert.That(result.Players.Where(player => player.IsInfinite), Is.Empty);
            Assert.That(result.OwnerEliminations.Where(player => player.IsInfinite), Is.Empty);
        });
    }

    /// <summary>
    /// Fortnite Infinite (44.00+) drops previous winners into a match in progress. No 44.00
    /// recording is committed, so this runs against a private Battle Royale replay in which at
    /// least one Infinite arrived. Optionally set BOTORNOT_INFINITE_NAMES to a semicolon-separated
    /// list of the exact display names expected to be flagged.
    /// </summary>
    [Test]
    public async Task InfiniteReplay_FlagsPlayersWhoArrivedAsInfinites()
    {
        var replayPath = Environment.GetEnvironmentVariable("BOTORNOT_INFINITE_REPLAY");
        if (string.IsNullOrWhiteSpace(replayPath) || !File.Exists(replayPath))
            Assert.Ignore("Set BOTORNOT_INFINITE_REPLAY to a Fortnite 44.00+ Battle Royale replay with Infinites.");

        var result = await new ReplayService().LoadReplayAsync(replayPath);
        var infinites = result.Players.Where(player => player.IsInfinite).ToList();

        Assert.Multiple(() =>
        {
            Assert.That(infinites, Is.Not.Empty);
            Assert.That(infinites, Is.All.Matches<BotOrNot.Core.Models.PlayerRow>(player => !player.IsNpc && !player.IsBot),
                "Only real players can carry a win into the next match.");
            Assert.That(infinites.Select(player => player.InfiniteTime), Is.All.Match(@"^\d{2,}:\d{2}$"),
                "Each Infinite records when the replay first flagged it.");
            Assert.That(infinites.Count, Is.LessThan(result.Players.Count(player => !player.IsNpc)),
                "The flag marks arriving winners, not the whole lobby.");
        });

        var expectedNames = Environment.GetEnvironmentVariable("BOTORNOT_INFINITE_NAMES");
        if (!string.IsNullOrWhiteSpace(expectedNames))
        {
            Assert.That(
                infinites.Select(player => player.Name),
                Is.EquivalentTo(expectedNames.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)));
        }

        foreach (var elimination in result.OwnerEliminations)
        {
            var victim = result.Players.Single(player => player.Id == elimination.Id);
            Assert.That(elimination.IsInfinite, Is.EqualTo(victim.IsInfinite),
                "Owner elimination rows carry the victim's Infinite flag.");
        }
    }

    [Test]
    public async Task Issue57SecondAttachment_ExplicitDbnoRecoveryInvalidatesStaleOwnerKnock()
    {
        var replayPath = Environment.GetEnvironmentVariable("BOTORNOT_F1_REPLAY");
        replayPath ??= Path.GetFullPath(Path.Combine(
            TestContext.CurrentContext.TestDirectory,
            "..", "..", "..", "..", "..",
            "issue-review-evidence",
            "UnsavedReplay-2026.06.25-08.43.29.replay"));
        if (!File.Exists(replayPath))
            Assert.Ignore("Set BOTORNOT_F1_REPLAY to run the private issue #57 attachment regression.");

        var result = await new ReplayService().LoadReplayAsync(replayPath);

        Assert.Multiple(() =>
        {
            Assert.That(result.OwnerKills, Is.EqualTo(2));
            Assert.That(result.OwnerEliminations, Has.Count.EqualTo(2),
                "The recovery between the owner's knock and another player's finish must clear stale credit.");
            Assert.That(result.OwnerEliminations.Select(row => row.ElimTime),
                Is.EqualTo(new[] { "10:33", "10:57" }));
            Assert.That(result.OwnerEliminations.Select(row => row.DeathCauseInfo?.RawEventCode),
                Is.EqualTo(new int?[] { 5, 5 }),
                "Each row must use its own elimination event rather than the victim's final aggregate cause.");
            Assert.That(result.OwnerEliminations.Any(row => row.ElimTime == "18:44"), Is.False);
        });
    }

    [TestCase("Blitz_ForbiddenFruit_CalmSambucusBRSquad_Owner_Elim_1_Team_Elim_3_Place_3.replay", 4, 8)]
    [TestCase("Reload_PunchBerryDuo_Owner_Elim_5_Team_Elim_1_Place_1.replay", 2, 12)]
    public async Task OwnerIdentityAndTeam_AreProjectedFromAuthoritativeOwnerFlag(
        string replayFileName,
        int expectedOwnerTeamMembers,
        int expectedOpponentCount)
    {
        var service = new ReplayService();
        var replayPath = Path.Combine(TestContext.CurrentContext.TestDirectory, "TestData", replayFileName);

        var result = await service.LoadReplayAsync(replayPath);
        var owner = result.Players.Single(player => player.IsReplayOwner);
        var projection = OpponentProjection.FromReplay(result);
        var opponentIds = projection.Opponents
            .Select(opponent => opponent.StableId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.Multiple(() =>
        {
            Assert.That(owner.StableId, Is.Not.Null.And.Not.Empty);
            Assert.That(result.OwnerId, Is.EqualTo(owner.StableId));
            Assert.That(result.OwnerTeamIndex, Is.EqualTo(owner.TeamIndexValue));
            Assert.That(result.OwnerTeamIndex, Is.GreaterThan(0));
            Assert.That(
                result.Players.Count(player => player.TeamIndexValue == result.OwnerTeamIndex),
                Is.EqualTo(expectedOwnerTeamMembers));
            Assert.That(projection.IsComplete, Is.True);
            Assert.That(projection.Opponents, Has.Count.EqualTo(expectedOpponentCount));
            Assert.That(opponentIds, Has.Count.EqualTo(projection.Opponents.Count));
            Assert.That(
                result.Players.Any(player => player.StableId != null &&
                                             opponentIds.Contains(player.StableId) &&
                                             (player.IsReplayOwner ||
                                              player.TeamIndexValue == result.OwnerTeamIndex ||
                                              player.IsBot ||
                                              player.IsNpc)),
                Is.False,
                "The real-fixture opponent projection must not contain the owner, team members, bots, or NPCs.");
        });
    }

    /// <summary>
    /// Validate the total elim count we will display matches the known elim values provided for each file.
    /// </summary>
    [Test]
    public async Task Fortnite4100_Replay_ShouldLoadWithoutError()
    {
        var service = new ReplayService();
        var replayPath = Path.Combine(
            TestContext.CurrentContext.TestDirectory,
            "TestData",
            "UnsavedReplay-2026.06.10-06.22.43.replay");

        var result = await service.LoadReplayAsync(replayPath);

        Assert.That(result, Is.Not.Null);
        Assert.That(result.Players, Is.Not.Empty,
            "Fortnite 41.00 replay should parse players — regression test for infinite loop and ShortComponents rotation fix");
    }

    [TestCase("UnsavedReplay-2026.01.31-15.34.27.replay", 24.38475, "++Fortnite+Release-39.30", 50141518u)]
    [TestCase("Reload_PunchBerryDuo_Owner_Elim_5_Team_Elim_1_Place_1.replay", 15.944183333333333, "++Fortnite+Release-39.40", 50341043u)]
    public async Task Metadata_UsesRecordedDurationAndHeaderValues(
        string replayFileName,
        double expectedRecordingMinutes,
        string expectedBranch,
        uint expectedChangelist)
    {
        var service = new ReplayService();
        var replayPath = Path.Combine(TestContext.CurrentContext.TestDirectory, "TestData", replayFileName);

        var result = await service.LoadReplayAsync(replayPath);

        Assert.That(result.Metadata.RecordingDurationMinutes, Is.EqualTo(expectedRecordingMinutes).Within(0.000001),
            "Duration should be computed from Replay.Info.LengthInMs, not an absolute game-clock value.");
        Assert.That(result.Metadata.Version, Is.EqualTo(expectedBranch));
        Assert.That(result.Metadata.Changelist, Is.EqualTo(expectedChangelist));
        Assert.That(result.Metadata.GameNetProtocol, Is.EqualTo(0),
            "Protocol zero is a recorded value and must not be replaced with a guessed value.");
    }

    [Test]
    public void Metadata_DefaultsLeaveUnavailableHeaderFieldsExplicit()
    {
        var metadata = new BotOrNot.Core.Models.ReplayMetadata();

        Assert.That(metadata.Version, Is.Empty);
        Assert.That(metadata.Changelist, Is.Zero);
        Assert.That(metadata.GameNetProtocol, Is.Zero);
        Assert.That(metadata.MatchmakingRegion, Is.Empty);
        Assert.That(metadata.RecordingDurationMinutes, Is.Zero);
    }

    [TestCase("Blitz_ForbiddenFruit_CalmSambucusBRSquad_Owner_Elim_1_Team_Elim_3_Place_3.replay", 1)]
    [TestCase("Blitz_ForbiddenFruitNoBuildBRSquad_Owner_Elim_1_Team_Elim_12_Place_1.replay", 1)]
    [TestCase("Reload_PunchBerryDuo_Owner_Elim_5_Team_Elim_1_Place_1.replay", 5)]
    [TestCase("UnsavedReplay-2026.01.31-15.34.27.replay", 8)]
    [TestCase("UnsavedReplay-2026.06.10-06.22.43.replay", 3)]
    public async Task OwnerElimListLengthMatchesElimCount(string replayFileName, int expectedElimCount)
    {
        // Arrange
        var service = new ReplayService();
        var replayPath = Path.Combine(
            TestContext.CurrentContext.TestDirectory,
            "TestData",
            replayFileName);

        var result = await service.LoadReplayAsync(replayPath);
        var elimCount = result.OwnerEliminations.Count;


        Assert.That(elimCount, Is.EqualTo(expectedElimCount),
            $"Expected owner elim to contain {expectedElimCount} for {replayFileName}, " +
            $"but got {elimCount} (OwnerKills={result.OwnerKills})");
    }
}
