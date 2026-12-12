# CLAUDE.md

## Project Overview

BotOrNot is a cross-platform desktop application that analyzes Fortnite replay files (`.replay`) to identify which players in a match are bots versus real players. It parses replay data to show lobby breakdowns, bot detection results, elimination tracking, platform distribution, and match metadata.

## Tech Stack

- **Language**: C# / .NET 10.0 (nullable enabled, implicit usings)
- **UI Framework**: Avalonia UI 11.2.2 (cross-platform desktop)
- **MVVM**: ReactiveUI
- **Replay Parsing**: FortniteReplayReader 3.0.13-botornot (patched local build from pinned upstream `2fc699e`, including replay-frame timestamps, safe-zone phase projection, recorder reconciliation, Fortnite 41.00 decoder fixes, selective summary-read hooks, replay read optimizations, late export-group retry, and the Fortnite Infinite player flag)
- **Testing**: NUnit 4.2.2 with coverlet
- **CI/CD**: GitHub Actions (build on push/PR, release on tag push)

## Solution Structure

```
BotOrNot.sln
├── BotOrNot.Core/           # Core library - replay parsing, models, services
│   ├── Models/
│   │   ├── PlayerRow.cs         # Player data model (Id, Name, Bot, Platform, Kills, etc.)
│   │   └── ReplayData.cs        # Top-level replay result + ReplayMetadata
│   ├── Services/
│   │   ├── ReplayService.cs     # Main service: parses .replay files into ReplayData
│   │   ├── DeathCauseHelper.cs  # Maps numeric death cause codes to display names
│   │   ├── PlatformHelper.cs    # Maps platform codes (WIN, PS5, XBL) to friendly names
│   │   ├── PlaylistHelper.cs    # Maps playlist IDs to display names from embedded JSON
│   │   └── ReflectionUtils.cs   # Reflection helpers for reading FortniteReplayReader objects
│   └── Data/
│       └── PlaylistMappings.json  # Embedded resource: playlist name → display name
├── BotOrNot.Avalonia/       # Desktop UI application
│   ├── Views/
│   │   └── MainWindow.axaml(.cs)  # Main window with DataGrids and file picker
│   ├── ViewModels/
│   │   └── MainWindowViewModel.cs # Loads replay, computes stats, binds to UI
│   ├── Converters/
│   │   └── BotColorConverter.cs   # Bot status → colored dot (green/red/gray)
│   ├── App.axaml(.cs)            # Application entry
│   └── Program.cs               # Main entry point
├── BotOrNot.Tests/          # Unit tests
│   ├── ReplayServiceTests.cs    # Tests against real .replay files in TestData/
│   └── TestData/                # Sample replay files for testing
└── DebugReplay/             # Debug console tool for inspecting replay data
```

## Build & Run

```bash
# Build
dotnet build

# Run the desktop app
dotnet run --project BotOrNot.Avalonia

# Run tests
dotnet test

# Publish self-contained Windows x64 build
dotnet publish BotOrNot.Avalonia/BotOrNot.Avalonia.csproj \
  --configuration Release --runtime win-x64 --self-contained true \
  -p:PublishSingleFile=true
```

## Key Architecture Decisions

### Reflection-based replay reading
`ReflectionUtils` provides a cached reflection layer over the FortniteReplayReader library's `PlayerData` objects. This decouples the app from the library's internal property names and handles missing/null properties gracefully. Properties are looked up by multiple candidate names (e.g., `PlayerId`, `UniqueId`, `NetId`).

### Elimination credit logic
The `ReplayService` implements knock/finish tracking with a 60-second window. The owner gets credit for an elimination if:
1. They directly finish a player (no active knock exists), OR
2. They knocked the player and the finish happens within 60 seconds (regardless of who finishes)

Stale knocks (>60s) are treated as revives and don't grant credit.

### NPC filtering
NPCs (wildlife, bosses) are identified by having their Player ID equal to their Player Name. They are excluded from player counts and bot/human breakdowns but still appear in the players list.

### Infinite detection
Fortnite Infinite (v44.00+, internal codename BrightCalm) drops a previous match's winners into a match in progress as "Infinites" (the game data calls them Champions). Each player state carries a `BP_PSC_BrightCalm_C` component whose `bIsChampion` property is replicated only once the player is an Infinite, so its export group arrives long after the component was first seen. The parser patch therefore retries unresolved export groups (backport of upstream `6ce5d9a`) and latches `PlayerData.IsInfinite` plus the replay time of the first observation. `ReplayService` copies that to `PlayerRow.IsInfinite` / `InfiniteTime`; the match view shows it as the "Infinite" column in the owner-eliminations, squad, and players grids, and as a summary-bar pill when the recorder was an Infinite. Typing `infinite` in the filter box narrows the grids to Infinites.

### Winner detection
Winners are determined from `GameData.WinningTeam` and `GameData.WinningPlayerIds`. All players on the winning team get `Placement = "1"` and their death cause is set to "N/A Won Match".

## Testing

Tests run against real `.replay` files in `BotOrNot.Tests/TestData/`. Test file names encode expected values (e.g., `Owner_Elim_5_Team_Elim_1_Place_1`). Key test scenarios:
- Owner elimination count accuracy
- Knocks excluded from elimination list
- Death cause resolution
- Winning team extraction and placement
- Team kills extraction
- Playlist name mapping

## Release Process

Push a git tag matching `v*` to trigger the release workflow, which builds a self-contained Windows x64 zip and creates a GitHub release with auto-generated release notes.

## Common Development Tasks

- **Add a new death cause**: Add entry to `DeathCauseHelper.DeathCauses` dictionary
- **Add a new platform**: Add entry to `PlatformHelper.PlatformNames` dictionary
- **Add a new playlist mapping**: Update `PlaylistMappings.json` in `BotOrNot.Core/Data/`
- **Add a weapon tag fallback**: Add to `DeathCauseHelper.WeaponTagMappings`
- **Change the parser patch**: Edit a checkout of upstream at the pinned commit with the current patch applied, regenerate `patches/fortnite-replay-reader-botornot.patch` with `git diff` (LF line endings; `apply-patches.py` leaves files the patch adds untracked, so run `git add -N` on those and on any file you add, or `git diff` will leave them out), bump the `-botornot` package version everywhere it appears (both workflows, `scripts/build-local-parser.ps1`, `BotOrNot.Core.csproj`, `DebugReplay.csproj`) so stale NuGet caches are not reused, then run `scripts/build-local-parser.ps1`
- **Add a new column to the UI**: Add `DataGridColumn` in `MainWindow.axaml` for both grids, add property to `PlayerRow` if needed, extract from `PlayerData` in `ReplayService`
