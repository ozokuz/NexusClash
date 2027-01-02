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
- mechanical C# rules: sealed classes, XML `<summary>` on top-level types outside tests, and no non-`%` string paths in `GetNode` in Godot code,
- no key, mouse button or modifier named in the game code outside the table of actions and the few fixed inputs that `tools/check.py` lists.

The source checks run first, then the build; the rest runs side by side against that build. Each stage prints its time and is flagged SLOW past 120 s; treat a slow stage as a bug to fix, not a cost to route around. A passing run stamps the tree it checked, and `check.py --status [REV]` reports whether a full run passed on that tree.

Remove a file from the line-count allowlist when it falls within the limit, and update its path when you move it.

The `.editorconfig` style rules are errors, so `dotnet format --verify-no-changes` fails on any of them. `dotnet format` fixes `var` and braces itself; it cannot fix naming (IDE1006), so rename by hand or with your IDE. Renaming an `[Export]` field also renames its key in every `.tscn` and `.tres` that sets it, including the node's `node_paths=PackedStringArray(...)` list; Godot silently drops a key that no longer matches.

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
- **Two seeded RNGs, and streams worked out from the Map seed.** Gameplay randomness comes only from the match RNG (`Match.Random`), seeded from the Map seed, or, for neutral things and events such as a Walkout, from `Match.EventRandom`, seeded from the Event seed. The Event seed stays secret while the match runs: never put it in a view, a LAN packet, a log or `MatchSettings`. No `Random.Shared`, `new Random()` or `Guid.NewGuid()`. What has to stay the same whatever else is drawn has a stream of its own, worked out from the Map seed: `MatchRandom.ForStorm`, `ForGround` for what lies buried, `ForDome` for hits on an open dome, or from the Event seed: `ForMapEvent`, `ForStory`, `ForGlades` and `ForSurveys`. A new use gets a new salt, never the numbers of another. Cosmetic randomness belongs to the game.
- **Ordered iteration.** Every tick phase iterates in a documented order: Sides in Seat order, then entity id. Never let `Dictionary`/`HashSet` enumeration order, hash codes or reference identity decide an outcome. Avoidance keeps its own fixed order.
- **One maths class.** Gameplay maths goes through the simulation's maths class, so transcendental functions can be swapped for deterministic ones in one place.
- **No statics.** The library holds no static mutable state, so many matches run in parallel in one process. Static members are pure functions or immutable constants.
- **No delegates in state.** Simulation state holds no C# events, delegates or lambdas. Behaviour lives in code chosen by data, so keyframes miss nothing hidden in a subscription. Report what happened through tick events and order outcomes instead.
- **Id-only references.** Entities refer to each other only by `EntityId`, resolved when used. Ids increase through the match and are never reused; zero means "none". Dead entities are removed at one fixed point in the tick.
- **Definitions are records.** Tuning arrives as immutable definition records keyed by stable definition ids, never as Unit or building type enums or switches. The definition chooses an entity's behaviour parts.
- **Everything is captured.** Every piece of state, RNG state and fog included, belongs to the one serializable walk that produces both keyframes and the state hash. Bot state and session state (such as "interrupted") stay out of Match.
- **Validation lives in Match.** Every order is checked by Match (ownership, Defeat, visibility, affordability, placement) and answered with an outcome. Rule queries such as placement previews never change state.
- **Text is the UI's job.** Status and rejection reasons are enums; the game formats them.
- **Version bumps go in the ledger.** A bump of `SimulationVersion.Current` adds a line to `SimulationVersion.Bumps` saying what changed, so two branches bumping to the same number conflict instead of merging silently.

## Godot game

`NexusClash.Game` is a client of the simulation (ADR 0011): it converts Resources into definition records, drives the clock in real time, turns input into orders, draws a filtered MatchView interpolated between ticks, plays effects from tick events, and moves bytes over ENet and to and from files. Paths in this section are relative to `src/NexusClash.Game/`, which is `res://`.

- **Nodes draw the simulation and send it orders; they never own gameplay state.** A node may hold view state (selection highlight, interpolation, effects, health bars) and reconciles against the MatchView by `EntityId`. A rule, a timer that affects the match or a gameplay number in a node is a bug.
- Write game code in C#. Use GDScript only for tool scenes.

### Layout

```text
Game/           adds no namespace segment: Game/World/MapGeneration/ is NexusClash.World.MapGeneration
  App/          app-lifetime autoloads and boot, including scene routes, settings and audio
  Match/        match scene, MatchController, MatchConfig, SideState, match_rules.tres, each Match mode in Modes/
  Factions/     the Faction Definition Resource and each Faction's .tres
  Heroes/       each Hero and Hero building in a folder of its own, ability Resources, Effects/, Icons/, Visuals/
  Cards/        the card, Scheme and shock Resources, Effects/ (one class per kind of effect), Props/ on the Map,
                Icons/, and the cards themselves in Schemes/, Patents/ and Shocks/
  MapEvents/    each Map event's .tres, Contests/ (one class per kind of contest, with the stories' in Company/, Egg/
                and Heir/), Effects/, Stories/, Icons/
  Glades/       what Glades are made of: Contents/, Covers/, Signs/, Openings/, Creatures/, Burdens/, Relics/, Ruins/,
                and Parts/ of combined ones
  Peoples/      each neutral people's .tres, Wishes/ and Gifts/ (one class per kind), Icons/
  World/        match world building, the drawn land, lighting and Deposit spawning
    Environments/   each Environment and its look (docs/environments.md), with what shocks look like in Weather/
    Exchange/       the Exchange in the middle of the Map
    Border/         the line on the edge of the Map, and how all beyond it fades
    Land/           the ground as it is drawn, what lies and grows on it, and the land beyond the Map
    MapGeneration/  the Map generator tuning Resource and its conversion to the simulation's rules
    Storm/          the weather of an Omen and a Storm, and lightning; Cover/ shows what is in the lee or has air
    Growth/         stumps and trees that grow back
    Clearing/       the ground Workers were told to clear, as it is marked, and the words for it
    Masses/         a fill that is one mass, such as a field of rock, as one mesh
    Silhouettes/    Units and Carts that shine through the Deposits in front of them
    Landmarks/ Traders/  the towers in the fog, and where traders land
    Carts/ Roads/ Depots/ Power/ Stakes/  Carts, roads, networks and claims on the ground
    Borders/ Links/ Expeditions/ Statecraft/ Wounded/  what research adds: borders, hoists, balloons and pipes,
                strange places, ports and posts, and who lies wounded
    MapEvents/ Events/  how events are drawn on the Map, and the props of each event in a folder of its own
    Glades/ Peoples/    Glades, with the props of each in a folder of its own, and settlements with their flags
  Research/     technologies, Study and deed Resources, each technology in Technologies/, Icons/
  Entities/
    Units/      Unit base, parts any Unit can have (CombatUnitLogic), Worker/, CombatRobot/,
                HumanWorker/, Guard/, Mage/
    Buildings/  Building base, ProductionBuilding, Hq/, ResourceStation/, MetalFactory/,
                MunitionsFactory/, RobotFactory/, Turret/, ConstructionSite/,
                ElaranHq/, House/, Barracks/, Smelter/, ManaWell/, ArcaneTower/, WeatherVane/
    Deposits/
  Systems/
    Goods/ Orders/ Construction/ Production/ Combat/ FogOfWar/ Bot/ Lan/ Replays/
  Player/       camera controller, input, selection and control bindings
  Ui/
    Kit/        theme.tres (lettering, sizes, room, and which colour and surface each variation has) and its
                UiFrames in Theme/Common, Hud and Screens; Looks/ (one UiLook for each look: the colours,
                textures and how each surface is drawn); Fonts, Icons, widget scenes and tooltips
    Screens/    Title/ Pause/ Result/ Replays/
    Hud/        Panels/ (the one system for panels that open, close and move: HudPanelTable says how to add one)
                Notices/ (the one list for all that needs an answer or runs out: MatchNotices reads it, NoticeBoard decides what shows)
                TopStrip/ Minimap/ InputMode/ BuildBar/ SelectionPanel/ FactoryPanel/ Market/ Rivals/ Buyouts/ Deals/
                Schemes/ Auctions/ Shocks/ Effects/ Weather/ Mood/ Trade/ Flow/ IdleFinder/ Reasons/ RuleStates/
                Research/ Statecraft/ MapEvents/ Glades/ Peoples/
                Hints/ Playback/ Spectator/
    MapEvents/  texts and rows of events that the HUD and the setup dialogs share
    World/      health bars, placement hint chip and cursor message box
    Dialogs/    Settings/ Controls/ FieldGuide/
  Data/         catalog .tres files
Tools/          tool scenes and their C# bridges (namespace NexusClash.Tools)
```

- Keep an entity's scene, root script, per-entity components and Definition Resource in its feature folder. Put features built around a `Control` in `Game/Ui/`. A Hero, its abilities and its Hero building live in `Game/Heroes/`, with one Resource class per kind of ability effect in `Game/Heroes/Effects/`.
- Keep tool scenes and their C# bridges together in `Tools/`, including `ScreenshotStagingBridge`, `BuildPreviewBridge` and `BuildPreviewSet`.

### Scenes and Resources

- Author Units, buildings, Construction sites, Deposits and UI in Godot scenes. Style UI with a Theme Resource (ADR 0006).
- Keep every gameplay tuning number in a custom Resource saved as `.tres`: costs, HP, construction times, Unit stats, Goods, and Map generator tuning, fairness tolerances and the retry budget in `match_rules.tres`. The game converts each Resource into a definition record when a match starts; neither C# constants nor duplicated C# defaults hold tuning.
- Give each Definition Resource its tuning values and a reference to its `PackedScene`. List Definitions in catalog Resources in `Game/Data/`. Keep a Faction's roster, opening Units and Goods, Unit cap and Bot plan in its `.tres` in `Game/Factions/`, the Units a factory produces in the factory's Definition, and recipes in `Game/Match/match_rules.tres`. What no Faction owns stays out of theirs: the recipes of the shared production buildings are in `Game/Data/industry_recipes.tres`, `metal_recipes.tres` (how every Faction makes Metal and Tools in Long Combined) and `household_recipes.tres`, and `Game/Entities/Buildings/shared_crew.tres` lists the Workers who crew those buildings, one per Faction.
- Don't type a tuning number into a description: name it, as in "Housing for {Housing}" or "{Effect.AttackFactor:%} faster", and `DataText` fills it in from the Resource. The other Factions' older texts still have numbers typed in; change them when you touch them.

### Exports, signals and services

- Wire nodes with typed `[Export]` references or fall back to `%UniqueName`. Author children in the scene instead of constructing them in `_Ready`. Keep string paths out of `GetNode` calls.
- Initialize required `[Export]` node fields with `= null!`, since Godot injects them.
- Use `[Signal]` for connections a scene or UI author would make in the editor. Use C# events for notifications between game code (never inside simulation state).
- Input for something the player does goes through `Player/GameActions.cs`, the table of actions with their defaults, and `ControlBindings`, which knows what the player changed. Text never names a key that can be changed: write `{key:select_hero}`, with the id of the action (in an interpolated string `{KeyText.Of(GameActions.SelectHero)}`), and show it with a `UiKeyedText`, which makes it a key cap and follows changes, or with `KeyText.Fill` where only plain text goes. Write the sentence so that it also holds for "(no key)", or leave that part out when `ControlBindings.Current.Label(action)` is empty. A key cap uses `UiHotkeyBadge.ShowAction`, or its `_actionId` in a scene. What is fixed (Esc, Enter, the arrows, left- and right-click) may be written out. A new action says in which `InputContext` it listens, so that it can only share a key where both are never active together.
- Give services a scene lifetime: autoloads for app-lifetime services and match-scene nodes for match-lifetime services. Reach match services through `[Export]` or a group.

### Review focus

- **Gameplay tuning in `.tres`**: new costs, durations, ranges, clearances and factors belong in a Resource, not in C#.
- **Replaced code is deleted**: when a change replaces a subsystem, its old code paths, scenes, nodes and Resources go in the same change. Look for callers of the old system and nodes that only it used. (`.editorconfig` makes unused private members an error; this covers what that rule can't see.)
- **LAN Guest and Replay parity**: new orders and UI actions must work on LAN Guests, where Seats and Spectators may differ, and record deterministically for Replays.

## Tests

- Test behaviour through public interfaces: give orders, advance ticks, and assert on order outcomes, tick events, the match result and what a viewer observes. Don't reach into private state.
- Simulation rules are tested with xUnit v3 in `NexusClash.Simulation.Tests` under plain `dotnet test`, without Godot. Build matches from Match settings and definition records, and use the real generated Map and pathfinder rather than fakes. Get them from `Shared/TestMaps.cs`, which makes each once and gives every match its own copy of the navmesh; only tests of Map generation, the navmesh or determinism make their own.
- Shipped numbers are written by hand only in the `.tres` Resources. The simulation tests and the profiler read them through `ShippedDefinitions`, from JSON in `Shared/ShippedData/` that `uv run tools/update_shipped_definitions.py` generates through the game's own `ToRecord()`; never edit it by hand. `check.py` compares hashes, so it finds a changed Resource without Godot. `ShippedDataTests` in the gdUnit4 suite converts everything again, so it also finds a changed `ToRecord()`, and `EveryFieldReachesItsRecordTests` finds a field that `ToRecord()` leaves out. `Shipped<Faction>.cs` holds ids only.
- Don't assert a shipped number because it is configured. A behaviour test that needs one reads it from `ShippedDefinitions`, or uses a definition of its own (`TestMatches.Definitions()`), so that tuning a number breaks no test but the match traces and claims about balance.
- A test of a later stage of a match starts there: it stages the stage with the Scenario Builder (`Shared/Scenarios/`) instead of playing a match from the start to reach it. A whole match played from the start for minutes is a Soak test (`[Trait("Category", "Soak")]`), which `tools/run_tests.py` and `tools/check.py` leave out by default (plain `dotnet test` runs them).
- A test of every world, Match mode, Format and Map preset takes them in turn (`FilledMaps.InTurn`) rather than in every combination, always with the same seeds, and gets its Maps from `TestMaps.Generate`, which the tests share. A Map that once broke a rule gets a test of its own.
- Determinism-sensitive scenarios also check that two runs give the same state hashes and that a keyframe restore continues to the same hash as an uninterrupted run.
- `MatchTraceTests` pins how matches play: fixed scenarios are sampled every five seconds and compared exactly with the baselines in `Matches/TraceBaselines/`. A refactor must leave them unchanged, even when it changes the state walk and so every state hash. If a refactor renames or reshapes the state the trace reads, adapt `Shared/Traces/MatchTraceReader.cs` to give the same text. Record new baselines with `uv run tools/update_match_traces.py` **only for an intended gameplay change**, commit them with that change and say why in the PR.
- A test that counts allocated bytes joins the `RunsAlone` collection and measures with `RunsAlone.BytesAllocatedBy`: beside other tests, a garbage collection makes code that allocates nothing measure a few KB.
- Test helpers that stage a match take trigonometry from `SimMath`, not `MathF`, whose results differ between C library versions.
- gdUnit4 tests cover only scenes, views, input and Resource conversion. They need `GODOT_BIN` and run headless through `uv run tools/run_tests.py`.
- Test folders mirror the folders of the project under test, with shared helpers in `Shared/`. A test class is named after its subject with a `Tests` suffix.
- Tests don't depend on each other or on run order, and share no static state (the Maps `TestMaps` shares are never written to).
- Python tooling has unit tests in `tools/tests/`, run by the checker.
