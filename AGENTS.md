# NexusClash

## Agent skills

### Issue tracker

Issues are tracked in GitHub Issues at github.com/ozokuz/NexusClash, using the `gh` CLI. See `docs/agents/issue-tracker.md`.

### Triage labels

The five triage roles map to the repo's scoped labels (`Status/...`, `Reviewed/Won't Fix`). See `docs/agents/triage-labels.md`.

### Domain docs

Single-context: one `GLOSSARY.md` and `docs/adr/` at the repo root. See `docs/agents/domain.md`.

## Project

A science-fantasy RTS and colony-logistics game built with **Godot 4.7.2 .NET (C#)**, evolved from the [RoboClash](https://git.nrth.xyz/ozoku/RoboClash) codebase with a clean git history. See [docs/vision.md](docs/vision.md) for the NexusClash design direction (multi-mode structure, asymmetric factions, environments, logistics, and v1 vertical slice). The match simulation is a Godot-free C# library with DotRecast pathfinding ([ADR 0011](docs/adr/0011-simulation-is-a-plain-csharp-library.md), [ADR 0012](docs/adr/0012-dotrecast-pathfinding-owned-by-the-simulation.md)).

### Repo layout

```text
NexusClash.slnx           solution
Directory.Build.props     shared build settings: net10.0, latest C#, nullable, warnings as errors
Directory.Packages.props  central package versions
global.json               pinned .NET SDK (the Godot.NET.Sdk version sits in the csproj)
src/NexusClash.Game/      the Godot project: project.godot, NexusClash.Game.csproj, export_presets.cfg
  Game/                   game features (res://Game/)
  Tools/                  Godot tool scenes and their C# bridges (res://Tools/)
src/NexusClash.Simulation/  the match simulation: plain C#, no Godot (the build fails if Godot is referenced)
tests/NexusClash.Simulation.Tests/  xUnit v3 tests for the simulation, no Godot needed
tests/NexusClash.Game.Tests/  Godot-backed gdUnit4 tests: their own Godot project referencing the game
tools/                    Python tooling run with uv, plus tools/tests/
docs/                     spec, vision, ADRs, agent docs
```

Open the Godot editor on `src/NexusClash.Game` (`godot --path src/NexusClash.Game`). All `res://` paths are relative to that folder. Exports go to `builds/` at the repo root.

### Coding standards

Game features live in `src/NexusClash.Game/Game/`. C# uses project-wide nullable reference types. Use [CODING_STANDARDS.md](CODING_STANDARDS.md) when editing C#, feature layout, scenes or Resources. Run `uv run tools/check.py` before every PR; it also runs the xUnit suite, and the gdUnit4 suite when `GODOT_BIN` is set (`--no-godot-tests` skips it). The entry point is [tools/check.py](tools/check.py). A passing run stamps the tree it checked: before merging or reporting work as tested, run `uv run tools/check.py --status [REV]`, which passes only when a full run passed on exactly that tree.

### Tooling

- **Tooling** uses whatever fits the job: Python via `uv run tools/<script>.py` (project-wide `pyproject.toml` + `uv.lock`, Python 3.14, Ruff for linting) and GDScript tool scenes where the Godot engine is needed.
- `tools/generate_assets.py` runs every asset generator (`uv run tools/generate_assets.py`) and locates Godot through `GODOT_BIN`.
- `tools/build_sounds.py` writes the sounds of the economy (a sale, a Share, the bell, a buyout, Schemes, auctions, forecasts), of the Map events, of the Weather (the storm bell, the phases, thunder, wind and rain), of Glades, Relics and neutral peoples, and of a test on a Testing Range as WAV files from a few notes and gusts of noise each; it needs nothing but Python.
- `tools/export_models.py [faction ...]` exports the models listed in `tools/model_table.py` from the concept-art `.blend` files to beside their scenes in `Game/`, and checks their sizes. It needs Blender 5 and the Git LFS files. `docs/ideas/concept-art/generator/rosters.py` adds the rest of a Faction's roster to its `.blend`, and makes `shared.blend`, the Stations, Construction site, scaffolding, piles and heaps of every Faction, `deposits.blend`, most Deposits no Faction owns, `land.blend`, Wood, Ore, Crystal and all that lies and grows on the land of both worlds, and `production.blend`, the shared production buildings, from the pictures in `docs/ideas/modes/art/production-chains/models.py`, `logistics.blend`, the Carts, roads and power buildings of Long Combined, `tiers.blend`, the HQs of its four Tiers, `colony.blend`, what its people live by (food, shelter, comforts, healing, watch, trade, air), and `research.blend`, what research builds, and, from the pictures of `docs/ideas/modes/art/{glades,map-events}/models.py`, `glades.blend`, `events.blend` and `peoples.blend`, `roster_breaker.py` makes `breaker.blend`, all that only the Breaker Fields have, `roster_dune.py` makes `dune.blend`, the land of the Restless Dunes, and `roster_wildlife.py` makes `wildlife.blend`, the animals and special places. Parts in a `lamp` or the `goods` material become meshes `Lamp` and `Goods`, for scenes to darken or tint.
- `tools/update_shipped_definitions.py` regenerates the shipped numbers that the simulation tests and `tools/balance.py` play with from the `.tres` Resources. Run it after any change to a definition Resource or a `ToRecord()`, and commit the JSON it writes. It needs `GODOT_BIN`; `check.py` fails without Godot when the JSON is out of date.
- `tools/balance.py <faction>` plays Bot matches against the Clankers and Elarans, several at once, and reports win rates and match lengths. With `--mode short_economy` instead of a Faction it plays that mode in each Format (`--formats`) with mixed Factions and Bot characters, and reports how matches ended, winners by character, Seat and Faction, Goods nobody traded, how many Schemes were played and found out, and how often a Scheme, a lead in Patents or a dividend may have decided a match. `--patents a,b` plays each of those matches without auctions, and again with one Side given each Patent, and reports what it gained, what its dividends rose by and how often it went broke; Bots make no use of Folding Walls. With `--mode long_combined` it plays colonies whose Bots have mixed Levels, and reports ends, lengths, what became of Map events and Glades, and Renown. `--set` and `--variant` try other numbers without editing any file.
- `tools/profile_sim.py` measures a tick, its view and Keyframes headless (`--list` names the scenarios), and `tools/measure_long_match_drawing.py` measures the game drawing the largest of them (`--scenario long_4_mineral`, `--quality` and `--size` choose the other world, a graphics quality and a size). [What a large Long match costs](docs/research/large-long-match-cost.md) holds the last numbers and the budget for each system.
- `tools/measure_fill_drawing.py` measures a frame of a running match on a Standard Map and the largest, with the dense fill of its world and on open ground (`--quick`: the two dense ones, in about a minute, with nothing built).
- `tools/list_glades.py` lists what the Glades of a match hold by its seeds, with their parts and any broken rule, or with `--matches N` how often each kind of Glade comes. That is secret in a match, so it is no part of the game.
- `tools/run_lan_loopback.py` runs two-process headless ENet verification (`--scenario movement|disconnect|result|version|factions|mineral-planet|short-economy|long-combined|storm|tide|research|glades`).
- `tools/capture_parity.py` captures the 1280×720 visual parity screenshot set into `build/parity/` for UI changes. `--size=1920x1080` takes larger ones, `--ui-scale=1.5` enlarges the UI as the game does in a window of that size, `--look=slate` shows another look of the UI, and `--measure=120` also prints the frame time, draw calls and primitives of each shot; with `--measure-looks=brass,glass` it measures looks against each other by turns.
- `tools/setup_worktree.py` prepares a fresh worktree: it copies the main checkout's `.godot` caches, runs the Godot import and builds. T3 Code runs it on worktree creation, and the scripts that launch Godot run its import steps themselves when a worktree has no `.godot` yet.
- `.venv/` contains a `.gdignore` file (ensured by `tools/check.py`, `tools/run_tests.py`, and `tools/generate_assets.py`) so Godot does not import the Python virtual environment.

### `GODOT_BIN`

Set the `GODOT_BIN` environment variable to the Godot 4.7.2 .NET **console** executable (for example on Windows, `Godot_v4.7.2-stable_mono_win64_console.exe`). Both GdUnit4 and Godot-backed scripts in `tools/` read `GODOT_BIN`.

### CI

GitHub holds the code, PRs and issues. `.github/workflows/sync-to-forgejo.yaml` mirrors every branch and tag to git.nrth.xyz/ozoku/NexusClash, where `.forgejo/workflows/ci.yaml` tests each push on our own hardware and reports the commit status `forgejo/test`. The PR check `ci` (`.github/workflows/ci.yaml`) waits for that status; PRs from forks and Dependabot run the same commands on a GitHub-hosted runner instead.

- Never push to the Forgejo mirror: the next sync overwrites it and deletes any branch or tag that isn't on GitHub.
- Large files use Git LFS and are stored on Forgejo, not GitHub: `.lfsconfig` holds the addresses and `.gitattributes` the file types. Run `git lfs install` once per machine. `git push` to GitHub uploads them to Forgejo over SSH, which is the one allowed way to write there. CI doesn't download LFS files, so before putting any under `src/` or `tests/`, turn on `lfs` for the checkout in both `ci.yaml` files.
- Untrusted code must never reach Forgejo. Don't sync `refs/pull/*`, use `pull_request_target`, or register our hardware as a GitHub runner without the user's approval.
- Keep the test commands and tool versions the same in both `ci.yaml` files.
- Forgejo doesn't test pushes to `integration/**`, so that no commit is tested twice. Push a commit on its own branch first, then move `integration/all` to it.
- To retry a failed or stuck `forgejo/test`, re-run the job on Forgejo first (the status links to it), then re-run `ci` on GitHub. Re-running only `ci` reads the old status again.

### Tests

Simulation tests are xUnit v3 in `tests/NexusClash.Simulation.Tests/` and need no Godot. Godot-backed C# tests live in `tests/NexusClash.Game.Tests`, a separate Godot project that references the game csproj. gdUnit4's multi-project support mounts the game into the test project's `res://` at test time, so game scenes and Resources load by their usual `res://` and `uid://` paths while the game assembly carries no test code. Tests mirror `Game/` (`tests/NexusClash.Game.Tests/Match/` for `Game/Match/`), with helpers in `Shared/`; a test file must not share a `res://` path with a game file. Godot reads some settings only at engine start: the window size comes from the test project's own `project.godot`, which repeats it, the test-project autoload `Shared/GameThemeInstaller.cs` applies the game's theme, and tests that check the game's configuration read its `project.godot` through `Shared/GameProjectSettings.cs`. Run targeted tests during iteration and both suites before opening a PR (`tools/run_tests.py` wraps `dotnet test`, runs both suites, and prints `godot.log` when the gdUnit4 suite fails; `--suite simulation|godot` picks one). Without `--filter` it runs the gdUnit4 suite as parallel `dotnet test --no-build` shards (`SHARDS` in the script, balanced by time) after one build, one for every two CPUs and at most four at a time to save memory (`NEXUSCLASH_GODOT_SHARDS` sets another number), the LAN tests after all others as they wait for real seconds, each with its own Godot user-data folder under `TestResults/gdunit-shards/` and its own range of loopback ports, and prints a failing shard's output and `godot.log`. A new test class falls into a shard by its namespace; `Ui.Screens` tests stay in one shard, as Match setup hosts on the fixed port 7777:

```sh
uv run tools/run_tests.py --suite simulation
uv run tools/run_tests.py --filter "FullyQualifiedName~HudSceneTests"
uv run tools/run_tests.py
uv run tools/run_tests.py --suite simulation --filter "Category=Soak"
```

Tests that play whole matches or colonies for minutes, or look at many Maps, are **Soak** tests (`[Trait("Category", "Soak")]`); CI runs them after the others. They check that matches end and colonies go on; win rates are for `tools/balance.py`. `check.py` always leaves them out. `run_tests.py` leaves them out too unless its `--filter` picks by Category (`--filter "Category=Soak"` runs only them) or you pass `--soak` (everything). Plain `dotnet test` runs them. `ResearchPathTests` plays colonies in code along the example paths of `docs/ideas/modes/research.md`, and `ResearchPaceTests` a Side that only studies: `ONLY_PATH="storm 2"` (or `whole`) picks one stage, `RESEARCH_SEED` another Map, and `RESEARCH_CHANGES` other numbers (`DefinitionOverrides`), so tune the costs of research with them. To test a stage of a match, stage it with the Scenario Builder in `tests/NexusClash.Simulation.Tests/Shared/Scenarios/` (`StageScenarios`) rather than playing minutes to reach it. `StageScenarios.All` is the catalogue a profiler plays.

`MatchTraceTests` compares fixed scenarios with committed baselines, to show that a refactor left play unchanged. If it fails after a refactor, fix the refactor. `uv run tools/update_match_traces.py` records new baselines; run it only for an intended gameplay change (see [CODING_STANDARDS.md](CODING_STANDARDS.md#tests)).

Or run `dotnet test` directly (the solution runs both suites):

```sh
dotnet test tests/NexusClash.Simulation.Tests
dotnet test NexusClash.slnx --settings .runsettings --filter "FullyQualifiedName~HudSceneTests"
dotnet test NexusClash.slnx --settings .runsettings
```
