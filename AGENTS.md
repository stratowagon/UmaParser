# AGENTS.md

Instructions for AI coding agents working in this repository.

## Project overview

UmaParser is a Windows desktop app for analyzing **Uma Musume: Pretty Derby** race capture JSON files — primarily **Team Trials (TT)** scores, but also Champions Meet, Room Match, and Practice Room captures.

- **README.md** — user-facing usage and feature descriptions.
- **This file** — build steps, architecture, and conventions for agents.

The solution is the WPF app, the Blazor WebAssembly shell, Core, Core.Desktop, and Core tests, plus a few dev-only console tools under `Tools/`. `UmaParser.Wpf` is the desktop UI. `UmaParser.Web` is the browser shell and references Core only. `UmaParser.Core` owns parsing, analysis, the settings model, and the screen models both shells display. `UmaParser.Core.Desktop` owns Sqlite `master.mdb` reads, AppData paths, path-based import, and the Windows theme reader.

## Repository layout

```
UmaParser.sln
├── UmaParser.Wpf/          WPF UI (MVVM by hand)
│   ├── Mvvm/               ObservableObject and RelayCommand
│   ├── ViewModels/         MainViewModel, tab list, Results, Team Analysis, Performance, Skills, Tracks, Options
│   ├── Views/              MainWindow, Options, and one view per tab
│   ├── Behaviors/          File drop forwarded to a command
│   ├── Converters/         CellBand to brush
│   ├── Services/           Shell dialogs and window monitors
│   └── Themes/             Light, dark, and System chrome; cell-band brushes
├── UmaParser.Web/          Blazor WebAssembly shell (references Core only)
│   ├── Components/         Skills and Tracks grids, plus placeholder tabs
│   ├── Services/           In-browser capture set (name + text + last modified)
│   └── wwwroot/            Static host page, base href, and .nojekyll
├── UmaParser.Core/         Browser-safe logic (no Sqlite, no Registry, no AppData requirement)
│   ├── Import/             JSON capture decoding from text (CaptureImportService.TryImport)
│   ├── Analysis/           Score/skill/track analysis engines
│   ├── Presentation/       Shared column lists and the Results, Team Analysis, Skills, and Tracks screens
│   ├── MasterData/         Catalog, embedded fallback, and GameMasterBootstrap
│   ├── DataModel/          Deserialized API/capture shapes
│   ├── ObjectModel/        App-level domain types (e.g. TeamTrialResult)
│   └── Settings/           Column preferences and window placement (in-memory settings model)
├── UmaParser.Core.Desktop/ Desktop I/O used by WPF (references Core)
│   ├── MasterData/         master.mdb via Sqlite, AppData paths, settings.json, cache file
│   ├── Import/             Path drops (CaptureFileImport) and the Documents capture folder
│   ├── Presentation/       Windows registry app theme (RegistryWindowsAppThemeReader)
│   └── Analysis/           Settings-file adapters for the Performance sort and sample thresholds
├── tests/
│   └── UmaParser.Core.Tests/  xUnit tests, scrubbed fixtures, and golden snapshots
└── Tools/                  Dev utilities (not shipped with the app)
    ├── ExportFallback/     Regenerates EmbeddedMasterFallback.cs from master.mdb
    ├── FixtureScrubber/    Copies race JSON to a new folder with trainer ids removed
    ├── ParseBench/         Team Trials parse timing (bind, decode, parse, total)
    ├── SkillProbe/         Skill data inspection
    └── SympathyNpcScan/    One-off data scan
```

## Build and run

Requires **.NET 8 SDK** on Windows (WPF).

```powershell
# Build the solution
dotnet build UmaParser.sln -c Release

# Run the tests (after the build)
dotnet test UmaParser.sln -c Release

# Run the WPF app (from repo root). This is the startup project.
dotnet run --project UmaParser.Wpf/UmaParser.Wpf.csproj -c Release

# Run the web shell (from repo root). No Node install. The console prints the localhost URL.
dotnet run --project UmaParser.Web
```

`UmaParser.Wpf` sets `EnableWindowsTargeting` itself, so a non-Windows build of the desktop project does not need an extra property. The Cloud Agent commands below still pass `-p:EnableWindowsTargeting=true`.

`tests/UmaParser.Core.Tests` is an xUnit v3 project. It runs from Visual Studio Test Explorer and from `dotnet test`. The repo-root `global.json` sets `test.runner` to `Microsoft.Testing.Platform` and does not pin an SDK version. The .NET 10 SDK requires that opt-in; without it, `dotnet test` stops before any test runs. The .NET 8 SDK ignores the setting and still runs the same `dotnet test` command through VSTest. `dotnet run --project tests/UmaParser.Core.Tests` also runs the suite. Tests boot through the embedded catalog (`GameMasterBootstrap.UseEmbeddedCatalog` / `GameMasterService.InitializeEmbeddedOnly()`) and use **EmbeddedMasterFallback** only — they must not read AppData or a live `master.mdb`, except the desktop master-path tests, which build a temporary database.

Scrubbed fixtures live in `tests/UmaParser.Core.Tests/Fixtures/` (see `manifest.json` for provenance). To add more, scrub a **copy** first. The tool never modifies the folder you point it at, and it refuses to write into that same folder:

```powershell
dotnet run --project Tools/FixtureScrubber -- <source-folder> <dest-folder> --owner <YourTrainerName>
```

`--owner` is the in-game trainer name to replace with `Player`. Other trainer names in that file become `Trainer01`, `Trainer02`, and so on. Copy the scrubbed files into a fixtures group, update `Fixtures/manifest.json`, and re-run `dotnet test`. Golden snapshots are compared as JSON. To accept a new or changed snapshot, re-run with `UPDATE_SNAPSHOTS=1` and commit the `.verified.json` file (see the comment on `Snapshot.Match`). A corpus smoke test runs only when `UMAPARSER_CORPUS` points at a folder of captures; otherwise it is skipped.

After changes, run `dotnet build` and `dotnet test` and confirm both succeed. The allocation budget below runs as part of that test suite.

Published executables land in `publish/`, `release/`, or `_publish-sc/` (all gitignored).

## Parse and load speed

Shared runners move a wall-clock sample by 20-30%, so these checks compare two sides of one machine, or compare allocated bytes with a checked-in budget. None of them uses an absolute millisecond limit.

### Allocation budget

`AllocationBudgetTests` parses every Team Trials fixture through `CaptureImportService.TryImport(fileName, utf8Bytes)`. That is the app pipeline: raw UTF-8, JSON bind, scenario decode, scenario parse, and model build. Around each file it reads `GC.GetAllocatedBytesForCurrentThread`. Two warm-up passes fill `ArrayPool` and statics. Five measured passes follow. The budget keeps the minimum of those passes, which is the steady state once rented buffers are warm.

The baseline is `tests/UmaParser.Core.Tests/Import/allocation-baseline.json`. The test prints actual against baseline for every file and for the total. It fails when a file or the total is more than 15% over. That margin is the headroom for another OS or a later SDK patch. A lower number stays green. Refresh the file when a real saving should become the new budget, and review the diff before committing.

Generate the file from a Release build. The comparison itself runs in Debug and Release. The updater refuses a Debug build so a Debug-only allocation cannot replace the budget CI enforces in Release.

```powershell
./.github/scripts/update-allocation-baseline.ps1
```

```bash
./.github/scripts/update-allocation-baseline.sh
```

Both set `UPDATE_ALLOCATION_BASELINE=1` and run that one test. The same command without the script:

```powershell
$env:UPDATE_ALLOCATION_BASELINE = "1"
dotnet test tests/UmaParser.Core.Tests/UmaParser.Core.Tests.csproj -c Release --filter FullyQualifiedName~AllocationBudgetTests
```

Adding or removing a Team Trials fixture fails the test until the baseline lists the same paths.

### Parse speed on a pull request

`ci.yml` runs a Linux job, **Parse speed (A/B)**, on `pull_request`. It checks out the pull request merge ref and the base tip, then builds `Tools/ParseBench` against each tree's `UmaParser.Core`. The bench project from the pull request is copied onto the base tree before that build, so both processes use the same harness. The bytes are the pull request's Team Trials fixtures (any JSON whose first 8 KB contains `race_start_params_array`, which is the same check the importer uses). `manifest.json` is skipped.

The bench is one round: load the bytes, warm up, then parse the set `--repeat` times. Bind, decode, parse, and model come from `ImportPhaseTiming`. `total` is the wall clock of the timed repeats. The job runs 7 rounds and swaps which side goes first each round. It compares the median of each phase.

Thresholds live in `.github/perf-thresholds.json`:

| Field | Default | Meaning |
| --- | --- | --- |
| `warnRatio` | `0.15` | total median more than 15% slower prints a warning |
| `failRatio` | `0.30` | total median more than 30% slower fails the job |
| `rounds` | `7` | interleaved rounds |
| `parseRepeats` | `4` | timed passes over the fixture set inside one process |
| `warmupRounds` | `1` | unmeasured web loads per side (the parse bench warms up inside the process) |

`PERF_WARN_RATIO`, `PERF_FAIL_RATIO`, `PERF_ROUNDS`, `PERF_PARSE_REPEATS`, and `PERF_WARMUP_ROUNDS` override the file for one run. Raise `parseRepeats` when a single pass is too short and the median jitters; that replays the same bytes, which is the larger batch.

The job appends a markdown table to the step summary and updates one pull request comment (`<!-- umaparser-parse-perf -->`). A fork token cannot comment. The script logs that and still enforces the threshold. Only `total` fails the job: a warning above 15%, a failure above 30%. Other phases stay in the table. A phase whose base median is at least 50 ms and which is slower than the fail ratio is marked and gets a warning annotation, and the job still passes unless `total` crossed 30%. Shorter phases (model build is well under 50 ms, and a zero on both sides is reported as no change) are too noisy for that annotation. The table includes each side's within-round spread, `(max - min) / median`, so a noisy runner is visible next to the comparison.

The bench project sets server GC and turns tiered PGO off. Both sides compile that project, so the setting is shared. It is there to keep a short batch from being one workstation GC pause.

The runner image also has newer SDKs. The CLI reads `global.json` from the working directory, and these jobs run from a parent of the two checkouts, so each job pins .NET 8 there with `use-dotnet-8.ps1` before `dotnet` runs. `wasm-tools` is installed for that SDK. The parse job does not enable the setup-dotnet NuGet cache: Core and the bench have no packages, and the cache post-step fails when `~/.nuget/packages` was never created.

Run it locally. Point both projects at the same build to read the harness noise:

```powershell
dotnet build Tools/ParseBench/ParseBench.csproj -c Release
python .github/scripts/perf_ab.py parse --base-project Tools/ParseBench/ParseBench.csproj --head-project Tools/ParseBench/ParseBench.csproj --fixtures tests/UmaParser.Core.Tests/Fixtures
```

`python3` is the same entry point. The script's `settings` subcommand prints the resolved thresholds.

### Web load speed

`.github/workflows/perf-web.yml` publishes the Release AOT build of `UmaParser.Web` for the base ref and for the pull request, serves each `wwwroot` on its own port, and drives headless Chromium with Playwright (`.github/perf-web`). The script sets `#capture-files` to the Team Trials fixtures at a fixed 1400x900 viewport and reads the `UmaParser load:` console line the shell already writes. Rounds alternate the same way as the parse job, after one unmeasured load per side. The gate is that line's `total`, with the same warn and fail ratios. The table also shows read, stage, publish, paint, bind, decode, and parse. A loading-path regression such as measuring column widths on every progress tick shows up in `paint` and `publish`, and in `total` when it is large enough to fail. The comment marker is `<!-- umaparser-web-perf -->`. One round is short enough that a single sample can move by tens of percent. The comparison uses the median of the 7 rounds. The within-side spread in the table is how a noisy runner shows up next to that median.

This is its own workflow because each side is a Release AOT publish, and that compile is most of the job. `ci.yml` already publishes the web app once to prove the AOT build. Putting two more publishes on every pull request would make the main check wait on them. `perf-web.yml` runs when the pull request changes `UmaParser.Web/`, `UmaParser.Core/`, or the perf workflow and scripts; when the pull request has the `perf-web` label; or when someone starts it with `workflow_dispatch` (optional `base` input, default `master`). A short precheck skips the publishes otherwise. NuGet restore uses the `setup-dotnet` cache. The wasm workload packs and the Playwright browser download have their own cache so a rerun does not download them again.

The label has to exist on the repository (`perf-web`). `workflow_dispatch` from the Actions tab runs the same job against the branch you select.

Locally, with Playwright installed from `.github/perf-web` (`npm ci` and `npx playwright install chromium`), two published folders:

```bash
cd .github/perf-web
node web-load-bench.mjs \
  --base-wwwroot /tmp/web-base/wwwroot \
  --head-wwwroot /tmp/web-head/wwwroot \
  --fixtures ../../tests/UmaParser.Core.Tests/Fixtures \
  --rounds 7 --warmup 1 --out /tmp/web-rounds
python3 ../scripts/perf_ab.py compare \
  --rounds-dir /tmp/web-rounds \
  --title "Web load speed" \
  --marker "<!-- umaparser-web-perf -->"
```

The script is run from `.github/perf-web` so Node resolves the Playwright package. `--base-url` and `--head-url` time servers that are already up. Pointing both URLs at one `dotnet run --project UmaParser.Web` (http://localhost:5280) measures harness noise and skips the AOT publish.

## Architecture rules

### Keep logic out of the UI

- **UmaParser.Core** owns parsing, analysis, the in-memory master-data catalog, domain types, the settings model, and the shared screen models (`UmaParser.Presentation`). It must not reference Sqlite, the Windows Registry, or AppData / LocalLow / Documents. A web host calls `GameMasterBootstrap.UseEmbeddedCatalog` (or `TryUseCacheJson`) and `CaptureImportService.TryImport`.
- **UmaParser.Core.Desktop** owns live `master.mdb` loading, the settings file, path-based capture import, and the registry theme reader. WPF references Core and Desktop. Do not move a shared calculation here.
- **UmaParser.Wpf** owns the WPF shell. New desktop screens go here and call Core. Do not reimplement a calculation in the view model. Desktop-only I/O goes through Desktop (`DesktopGameMaster`, `GameMasterSettingsStore`, `CaptureFileImport`).
- **UmaParser.Web** owns the Blazor WebAssembly shell. It references Core only. Startup calls `GameMasterBootstrap.UseEmbeddedCatalog`. The status line uses `GameMasterBootstrap.StatusLine`. Captures go through `CaptureImportService.TryImport` (file name, JSON text, and last-modified time). A drop parses every file into memory, then builds `SkillsScreen` and `TracksScreen` once. Progress text during that work must not rebuild the grids. It does not read `master.mdb`. `wwwroot/index.html` keeps `<base href="/" />` for local run. `.github/workflows/deploy-web.yml` rewrites that tag to `/UmaParser/` when it publishes to GitHub Pages.

### WPF organization

The window is MVVM by hand. Follow the existing folders:

| Area | Responsibility |
|------|----------------|
| `Views/MainWindow` | Shell, menus, tabs, drag-drop, window placement |
| `Views/` | One view per tab (Results, Team Analysis, Performance, Skills, Tracks) plus Options |
| `ViewModels/` | `MainViewModel`, one view model per tab, and Options |
| `Themes/` | Light, dark, and System appearance |
| `Services/` | File dialogs and monitor rectangles |
| `Mvvm/` | `ObservableObject` and `RelayCommand` |

Tab order is Results, Team Analysis, Performance, Skills, Tracks. A new screen is a view plus a view model that calls Core.

### Namespace

Projects use **`UmaParser`** as the root namespace (e.g. `UmaParser.Analysis`, `UmaParser.Import`, `UmaParser.Presentation`, `UmaParser.ViewModels`). Assembly names are `UmaParser.Wpf`, `UmaParser.Web`, `UmaParser.Core`, and `UmaParser.Core.Desktop`. `GameMasterService` and `DesktopGameMaster` stay `internal`. `UmaParser.Core.Desktop`, `UmaParser.Wpf`, `SkillProbe`, and `UmaParser.Core.Tests` are on Core's `InternalsVisibleTo` list. Desktop exposes its internals to WPF, SkillProbe, and the test assembly. The public web entry point is `GameMasterBootstrap`. The web project is not on that list.

## Domain concepts agents should know

### Capture types

Imports come from tools like [HorseACT](https://github.com/ayaliz/horseACT) as `.json` files. Team Trials captures are the primary use case; other race modes are supported but must not be mixed with TT in one drop. Only `.json` files are imported. Any other extension is skipped as an unsupported file.

### Roster consistency (Team Trials)

Team Analysis requires all 15 umas to be **consistent** across every dropped file:

1. Present in every file
2. Same running style in every file
3. Same team assignment in every file (slot changes within a team are OK)

If rosters differ, the Results tab still works (with outlier highlighting) but Team Analysis is disabled.

### Master data

Skill names, character names, track names, and outfit titles come from the game's `master.mdb` SQLite database when available (auto-detected from Steam install path, or user-selected via menu). Category 6 is the short character name (index = chara id). Category 4 is the full card name and category 5 is the outfit title (index = card id). If no DB is found, the app uses **`EmbeddedMasterFallback.cs`** — a generated snapshot checked into the repo.

Short outfit nicknames live in `UmaParser.Core/MasterData/OutfitNicknames.cs`. That file is hand-edited. The key is `card_id`. Original cards (id ending in 01) are not listed and display as the base character name. An alternate card displays as `Name (nickname)`. `Alt N` is a placeholder, where N is the variant with no leading zero (`100102` → `Alt 2`). An alternate card missing from the file uses that same text. For example `100102` → `Summer` displays as `Special Week (Summer)`. The comment on each line is the full card name. Write nicknames from the official category 5 title. Do not copy wording from GameTora or the wiki. When a drop contains more than one `trained_chara_id` for the same card, the label adds `#1`, `#2`, … in ascending id order. That string is the Performance row's display label.

The generated fallback stores category 4 and 5 together as `Outfits`, keyed by card id, with the character id (first four digits), the full card name, and the outfit title. `CharaShortNames` stays the per-character lookup.

To refresh embedded fallback data (requires a local `master.mdb`):

```powershell
dotnet run --project Tools/ExportFallback/ExportFallback.csproj
```

This overwrites `UmaParser.Core/MasterData/EmbeddedMasterFallback.cs` and updates `OutfitNicknames.cs` without replacing nicknames you set. It refreshes each comment from master data, adds `Alt N` for new alternate cards, and leaves every other value. Commit both files when game data changes.

**Never commit `*.mdb` files** — they are gitignored.

Open `master.mdb` read-only only at startup or on explicit refresh/browse, read once, and close it immediately. Never hold it open, and never write to it or its folder; the game writes to it during updates.

## Code style

- C# with **nullable reference types** enabled.
- Prefer `sealed` classes and `internal` visibility in Core unless the type is part of a public surface.
- Use `file-scoped namespaces` where surrounding files already do.
- Match naming in the folder you are editing (`GameMasterService`, `CaptureImportService`, etc.).
- Cell-band colors live in `UmaParser.Core/Presentation/CellBandPalette.cs`. WPF maps `CellBand` through `UmaParser.Wpf/Themes/CellBandBrushSource.cs`. The web shell calls `CellBandPalette` for those cells. Window chrome colors live in `UmaParser.Wpf/Themes/Light.xaml` and `Dark.xaml`. The web shell's matching chrome is `UmaParser.Web/wwwroot/css/app.css`. Do not add a third copy of those colors.
- Keep changes focused; no drive-by refactors or unrelated warning fixes.

## What to avoid

- Do not add markdown docs unless explicitly asked (README and this file are enough).
- Do not add NuGet packages without a clear need.
- Do not move `Tools/` projects into the solution unless asked — they are run ad hoc.
- Do not commit unscrubbed race captures. Fixtures under `tests/UmaParser.Core.Tests/Fixtures/` are already scrubbed; add new ones with `Tools/FixtureScrubber`.
- Do not hold `master.mdb` open or write to it or its folder. Open it read-only only at startup or on explicit refresh/browse, read once, and close it immediately. The game writes to it during updates.

## Commit guidance

- One logical change per commit when possible.
- If you regenerate `EmbeddedMasterFallback.cs`, mention the game/master version in the commit message.
- Tag releases follow the existing pattern (`V1.0`, `V1.1`, `V1.1.1`, `V2.1.0`). Pushing the tag publishes. See [Cutting a release](#cutting-a-release).

## Cutting a release

Merging to `master` runs CI only. A release is a `V*` tag on the commit that should ship.

```powershell
git checkout master
git pull origin master
git tag V2.2.0
git push origin V2.2.0
```

That push runs two workflows:

- `.github/workflows/release.yml` builds and tests on Windows, publishes a self-contained single-file `UmaParser.exe` whose file and product version are the tag (`V2.2.0` → `2.2.0`), and opens a GitHub Release with that exe and GitHub's generated notes. Edit the notes on the release page afterwards. A re-run replaces the exe and leaves the notes as they are.
- `.github/workflows/deploy-web.yml` publishes the web shell to GitHub Pages for the same tag.

Desktop publish settings are `UmaParser.Wpf/Properties/PublishProfiles/win-x64.pubxml` (self-contained, single-file, win-x64, compressed). The assembly name stays `UmaParser.Wpf`. The workflow copies `UmaParser.Wpf.exe` to `UmaParser.exe`.

One-time repo setting, or the Pages job fails while the desktop release still succeeds: **Settings → Pages → Build and deployment → Source: GitHub Actions**.

The release job creates the GitHub Release with `GITHUB_TOKEN` (`contents: write`). If that step fails with a 403, set **Settings → Actions → General → Workflow permissions** to **Read and write permissions**.

CI (`.github/workflows/ci.yml`) runs on pull requests and on pushes to `master`. The Windows job uploads `UmaParser.exe` as a workflow artifact. It does not create a release.

## Cursor Cloud specific instructions

Cloud Agent Builds preinstall the .NET 8 SDK and restore `UmaParser.sln` from `.cursor/environment.json` (`.cursor/install.sh`). Use the `dotnet` already on `PATH` from that Build. Install the SDK only when `dotnet` is missing or is not major version 8. Do not use Ubuntu’s `dotnet-sdk-8.0` apt package: it omits `Microsoft.NET.Sdk.WindowsDesktop`, and the WPF project then fails at `Microsoft.NET.Sdk.WindowsDesktop.targets`. When a reinstall is required, use Microsoft’s script (`https://dot.net/v1/dotnet-install.sh --channel 8.0`) into `/usr/share/dotnet` and symlink `dotnet` into `/usr/local/bin`, which is what the install script does. App hosts look for the runtime in that directory, so `dotnet test` does not need a shell profile.

The Cloud Agent VM is Ubuntu. `UmaParser.Wpf` still compiles here; it targets `Microsoft.WindowsDesktop.App` and does not launch (there is no Linux desktop runtime). `UmaParser.Web` builds and runs here with `dotnet run --project UmaParser.Web` (no `EnableWindowsTargeting`). That Debug run is the interpreter. `dotnet publish UmaParser.Web -c Release` compiles WebAssembly AOT and needs the `wasm-tools` workload, which `.cursor/install.sh` installs. `dotnet test` is the check that import and analysis work. The repo-root `global.json` does not select an SDK, so this SDK 8 install and the Pages workflow (`dotnet-version: 8.0.x`) are unchanged. Tests use embedded master data only. With no `master.mdb`, startup reports built-in names. The corpus smoke test stays skipped unless `UMAPARSER_CORPUS` is set.

```powershell
dotnet build UmaParser.sln -c Release -p:EnableWindowsTargeting=true
dotnet test UmaParser.sln -c Release -p:EnableWindowsTargeting=true
```
