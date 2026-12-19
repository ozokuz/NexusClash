# NexusClash coding standards

These rules cover the whole repo. `uv run tools/check.py` enforces the mechanical ones (see [Checks](#checks)); the rest are for authors and reviewers.

## Repo and projects

The repo is a .NET solution, `NexusClash.slnx`. Shared build settings (target framework, language version, nullable, warnings as errors) live in `Directory.Build.props`, package versions in `Directory.Packages.props` (a `PackageReference` names the package without a version) and the SDK is pinned in `global.json`. Python tooling lives in the repo-root `tools/` and runs with `uv run`.

```text
src/
  NexusClash.Simulation/    the match simulation: a plain class library with no Godot reference (ADR 0011)
  NexusClash.Game/          the Godot project: project.godot, its csproj and all res:// content
tests/
  NexusClash.Simulation.Tests/  xUnit v3 tests under plain `dotnet test`
  NexusClash.Game.Tests/        gdUnit4 tests of scenes, views, input and Resource conversion
tools/                      Python tooling and tools/tests/
docs/                       spec, vision, ADRs, agent docs
```

- Name projects `NexusClash.<Area>` and test projects `<project under test>.Tests`. A project's folder has the project's name.
- The game references the simulation; nothing in the simulation references Godot.
- Inside every project, folders are PascalCase and match namespaces: `src/NexusClash.Simulation/Combat/Shot.cs` is in `NexusClash.Simulation.Combat`. The root namespace is the csproj `RootNamespace`, or the project name.
- Name a C# file with one top-level type after that type, and a file with several top-level types after the group. C# filenames are PascalCase.
- Godot asset files (`.tscn`, `.tres`, images, shaders) are snake_case in every folder, because Godot exports are case-sensitive.
- Keep text files at or under 600 lines. This is a soft limit: split the file, or add it to the checker's allowlist with a reason in review.

### Checks

Run `uv run tools/check.py` before every PR. It runs:

- `dotnet format --verify-no-changes` with the `.editorconfig` style rules and analyzers,
- Ruff linting and the `tools/tests/` unit tests,
- per project, for every project under `src/` and `tests/`: the 600-line limit, folder and namespace naming, PascalCase C# filenames, snake_case Godot asset names,
- mechanical C# rules: sealed classes, XML `<summary>` on top-level types outside tests, and no non-`%` string paths in `GetNode` in Godot code.

Remove a file from the line-count allowlist when it falls within the limit, and update its path when you move it.

**Migration notes.** Two rules are still being rolled out, and the checker marks both with a constant so the follow-up tickets can switch them on:

- The new C# style rules (`var` when apparent, braces always, `_camelCase` private fields) are warnings in `.editorconfig`. The checker leaves them out of `dotnet format` through `PENDING_STYLE_DIAGNOSTICS` until the mechanical style pass applies them and makes them errors.
- `NexusClash.Game` and `NexusClash.Game.Tests` still have snake_case folders, listed in `SNAKE_CASE_FOLDER_PROJECTS`. Their namespaces already follow the PascalCase form of each folder, with `game/` adding no segment: `game/world/map_generation/` is `NexusClash.World.MapGeneration`, and the test project's `world/map_generation/` is `NexusClash.Tests.World.MapGeneration`. The folder rename makes them PascalCase and drops the exception.

## C# style

C# follows the [.NET runtime coding style](https://github.com/dotnet/runtime/blob/main/docs/coding-guidelines/coding-style.md), encoded in `.editorconfig`:

- File-scoped namespaces.
- `var` when the type is apparent from the right-hand side (`new`, a cast, a generic factory); an explicit type otherwise, built-in types included.
- Braces always, even around a single-line body.
- `_camelCase` for private fields; `PascalCase` for types, public members and constants; `camelCase` for locals and parameters.
- Seal classes by default. A class is `sealed`, `abstract` or `static`.
- Write an XML `<summary>` for every top-level type outside test code.
- Nullable references are enabled solution-wide and nullable warnings are errors. Mark references that can be absent with `?`; don't silence the compiler with `!` except where Godot injects the value (see [Godot game](#godot-game)).
- The solution builds with warnings as errors. Fix a warning rather than suppressing it; a suppression names its reason.

## Simulation

`NexusClash.Simulation` holds the whole match: state, rules and the fixed tick, the match RNG, the Map generator, pathfinding (ADR 0012), fog of war and Team memory, the Bot, keyframes and state hashes, and the LAN and Replay data model (ADR 0011). A Replay is re-simulated from recorded orders (ADR 0009), so the simulation must give the same result every time it runs the same orders on the same version. These rules keep it that way:

- **No Godot.** The project has no Godot reference and no `using Godot`. Use `System.Numerics` types.
- **Fixed tick.** Gameplay advances only in whole ticks. A tick has no notion of real time: no frame `delta`, clocks, timers or `DateTime` in simulation code. Orders apply only on tick boundaries.
- **One match RNG.** Gameplay randomness comes only from the match RNG seeded from the Map seed. No `Random.Shared`, `new Random()` or `Guid.NewGuid()`. Cosmetic randomness belongs to the game.
- **Ordered iteration.** Every tick phase iterates in a documented order: Sides in Seat order, then entity id. Never let `Dictionary`/`HashSet` enumeration order, hash codes or reference identity decide an outcome. Avoidance keeps its own fixed order.
- **One maths class.** Gameplay maths goes through the simulation's maths class, so transcendental functions can be swapped for deterministic ones in one place.
- **No statics.** The library holds no static mutable state, so many matches run in parallel in one process. Static members are pure functions or immutable constants.
- **No delegates in state.** Simulation state holds no C# events, delegates or lambdas. Behaviour lives in code chosen by data, so keyframes miss nothing hidden in a subscription. Report what happened through tick events and order outcomes instead.
- **Id-only references.** Entities refer to each other only by `EntityId`, resolved when used. Ids increase through the match and are never reused; zero means "none". Dead entities are removed at one fixed point in the tick.
- **Definitions are records.** Tuning arrives as immutable definition records keyed by stable definition ids, never as Robot or building type enums or switches. The definition chooses an entity's behaviour parts.
- **Everything is captured.** Every piece of state, RNG state and fog included, belongs to the one serializable walk that produces both keyframes and the state hash. Bot state and session state (such as "interrupted") stay out of Match.
- **Validation lives in Match.** Every order is checked by Match (ownership, Defeat, visibility, affordability, placement) and answered with an outcome. Rule queries such as placement previews never change state.
- **Text is the UI's job.** Status and rejection reasons are enums; the game formats them.

## Godot game

`NexusClash.Game` is a client of the simulation (ADR 0011): it converts Resources into definition records, drives the clock in real time, turns input into orders, draws a filtered MatchView interpolated between ticks, plays effects from tick events, and moves bytes over ENet and to and from files. Paths in this section are relative to `src/NexusClash.Game/`, which is `res://`.

- **Nodes draw the simulation and send it orders; they never own gameplay state.** A node may hold view state (selection highlight, interpolation, effects, health bars) and reconciles against the MatchView by `EntityId`. A rule, a timer that affects the match or a gameplay number in a node is a bug.
- Write game code in C#. Use GDScript only for tool scenes.

### Layout

```text
game/
  app/          app-lifetime autoloads and boot, including scene routes, settings and audio
  match/        match scene, MatchController, MatchConfig, SideState, SideId, match_rules.tres
  world/        match world building, environment and Deposit spawning
    map_generation/  the seeded Map generator, its stages and fairness checks
  entities/
    robots/     Robot base, worker/, combat_robot/
    buildings/  Building base, hq/, resource_station/, metal_factory/,
                munitions_factory/, robot_factory/, turret/, construction_site/
    deposits/
  systems/
    goods/ orders/ construction/ production/ combat/ fog_of_war/ bot/ lan/ replays/
  player/       camera controller, input, selection and control bindings
  ui/
    kit/        theme.tres and its StyleBoxes in theme/common, hud and screens,
                fonts, icons, widget scenes and tooltips
    screens/    title/ pause/ result/ replays/
    hud/        top_strip/ minimap/ build_bar/ selection_panel/ factory_panel/
    world/      health bars, placement hint chip and cursor message box
    dialogs/    settings/ controls/ field_guide/
  data/         catalog .tres files
tools/          tool scenes and their C# bridges (res://tools/)
```

- Keep an entity's scene, root script, per-entity components and Definition Resource in its feature folder. Put features built around a `Control` in `game/ui/`.
- Keep tool scenes and their C# bridges together in `tools/`, including `ScreenshotStagingBridge`, `BuildPreviewBridge` and `BuildPreviewSet`.

### Scenes and Resources

- Author Robots, buildings, Construction sites, Deposits and UI in Godot scenes. Style UI with a Theme Resource (ADR 0006).
- Keep every gameplay tuning number in a custom Resource saved as `.tres`: costs, HP, construction times, Robot stats, Goods, and Map generator tuning, fairness tolerances and the retry budget in `match_rules.tres`. The game converts each Resource into a definition record when a match starts; neither C# constants nor duplicated C# defaults hold tuning.
- Give each Definition Resource its tuning values and a reference to its `PackedScene`. List Definitions in catalog Resources in `game/data/`. Keep the starting Stockpile, Robot cap, starting Workers and recipes in `game/match/match_rules.tres`.

### Exports, signals and services

- Wire nodes with typed `[Export]` references or fall back to `%UniqueName`. Author children in the scene instead of constructing them in `_Ready`. Keep string paths out of `GetNode` calls.
- Initialize required `[Export]` node fields with `= null!`, since Godot injects them.
- Use `[Signal]` for connections a scene or UI author would make in the editor. Use C# events for notifications between game code (never inside simulation state).
- Give services a scene lifetime: autoloads for app-lifetime services and match-scene nodes for match-lifetime services. Reach match services through `[Export]` or a group.

### Review focus

- **Gameplay tuning in `.tres`**: new costs, durations, ranges, clearances and factors belong in a Resource, not in C#.
- **LAN Guest and Replay parity**: new orders and UI actions must work on LAN Guests, where Seats and Spectators may differ, and record deterministically for Replays.

## Tests

- Test behaviour through public interfaces: give orders, advance ticks, and assert on order outcomes, tick events, the match result and what a viewer observes. Don't reach into private state.
- Simulation rules are tested with xUnit v3 in `NexusClash.Simulation.Tests` under plain `dotnet test`, without Godot. Build matches from Match settings and definition records, and use the real generated Map and pathfinder rather than fakes.
- Determinism-sensitive scenarios also check that two runs give the same state hashes and that a keyframe restore continues to the same hash as an uninterrupted run.
- gdUnit4 tests cover only scenes, views, input and Resource conversion. They need `GODOT_BIN` and run headless through `uv run tools/run_tests.py`.
- Test folders mirror the folders of the project under test, with shared helpers in `Shared/` (`shared/` in `NexusClash.Game.Tests` until its folder rename). A test class is named after its subject with a `Tests` suffix.
- Tests don't depend on each other or on run order, and share no static state.
- Python tooling has unit tests in `tools/tests/`, run by the checker.
