# NexusClash coding standards

## Repo and projects

The repo is a .NET solution, `NexusClash.slnx`. Shared build settings (target framework, language version, nullable, warnings as errors) live in `Directory.Build.props`, package versions in `Directory.Packages.props` (a `PackageReference` names the package without a version) and the SDK is pinned in `global.json`. The Godot project lives in `src/NexusClash.Game/`: `project.godot`, `NexusClash.Game.csproj` and all `res://` content. Paths in the rest of this file are relative to that folder, which is `res://`. Python tooling stays in the repo-root `tools/`. Godot-backed tests live in their own Godot project, `tests/NexusClash.Game.Tests/`, which references the game csproj; its folders mirror `game/` (for example `match/` tests `game/match/`), with helpers in `shared/`.

## Placement

Author Robots, buildings, Construction sites, Deposits and UI in Godot scenes. Style UI with a Theme Resource. Write game behaviour in C# and use GDScript for tool scenes. Generate the Map in C# under `game/world/map_generation/` (ADR 0008).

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
tools/            tool scenes and their C# bridges (res://tools/)
```

- Keep an entity's scene, root script, per-entity components such as `WorkerBehavior` or `TurretBehavior`, and Definition Resource in its feature folder.
- Put rules that coordinate many entities or own match-wide state in `game/systems/`. Put features primarily built around a `Control` in `game/ui/`.
- Keep tool scenes and their C# bridges together in `src/NexusClash.Game/tools/`, including `ScreenshotStagingBridge`, `BuildPreviewBridge` and `BuildPreviewSet`.

## Resources

- Keep every gameplay tuning number in a custom Resource saved as `.tres`. This includes costs, HP, construction times, Robot stats and Goods. Map generator tuning, fairness tolerances and the retry budget live in `match_rules.tres`.
- Give each Definition Resource its tuning values and a reference to its `PackedScene`. Spawn entities from their Definitions and pass the Definition to the scene root.
- List Definitions in catalog Resources in `game/data/`. Keep the starting Stockpile, Robot cap, starting Workers and recipes in `game/match/match_rules.tres`.

## C# and asset style

- Use `snake_case` for folders, scenes, Resources, images and shaders. Use `PascalCase` for C# filenames.
- Name a file with one top-level type after that type. Name a file with several top-level types after the group. Follow feature folders in namespaces, as in `NexusClash.Systems.Combat`.
- Use file-scoped namespaces and explicit types instead of `var`. Use `camelCase` for private fields, omitting the underscore prefix. Use `PascalCase` for public members and constants.
- Seal classes by default and write an XML `<summary>` for each type. Braces are optional.
- Nullable references are enabled project-wide and nullable warnings are build errors. Use the project-wide setting and mark references that can be absent with `?`. Initialize required `[Export]` node fields with `= null!` for Godot injection.

## Wiring and service lifetime

- Wire nodes with typed `[Export]` references or fall back to `%UniqueName`. Author children in the scene instead of constructing them in `_Ready`. Keep string paths out of `GetNode` calls.
- Use `[Signal]` for connections a scene or UI author would make in the editor. Use C# events for notifications between code.
- Give services a scene lifetime. Use autoloads for app-lifetime services and match-scene nodes for match-lifetime services. Reach match services through `[Export]` or a group.

## Checks

Run `uv run tools/check.py` before every PR. It runs `dotnet format --verify-no-changes` with analyzers, Ruff linting, `tools/tests/` unit tests, the 600-line soft limit for text files in the Godot project's `game/` and in `tests/NexusClash.Game.Tests/`, `snake_case`/`PascalCase` naming checks, and mechanical C# checks (sealed classes, no non-`%` string paths in `GetNode`, XML `<summary>` on non-partial types in `game/`). Remove a file from the allowlist when it falls within the limit. Update the path when moving an allowlisted file that still exceeds the limit.

## Review focus

Automated checks cover syntax and naming; focus manual review on these recurring judgement calls:

- **Gameplay tuning in `.tres`**: new costs, durations, ranges, clearances, and factors belong in a `.tres` Resource, not C# constants or duplicated C# defaults.
- **LAN Guest proxy & Replay parity**: new Orders and UI actions must work on LAN Guests (where entities are network proxies and Seats/Spectators may differ) and record deterministically for Replays.
