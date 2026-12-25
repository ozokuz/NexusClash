# Editor-authored content and feature folders

> **Robot** in this ADR means any **Unit**. Since #73, **Robot** names only the **Clankers**' Units, and names in code that cover every Unit follow (`RobotState` is `UnitState`).

Unity parity was reached with v2.0.0, so the "1:1 port, no refactoring" clause of ADR 0004 no longer applies; the rest of ADR 0004 (synchronous navmesh rebake, avoidance mapping, no Unity/Godot LAN play) still holds. Until now everything — entity visuals, the whole UI and all tuning numbers — was built in C#, so nothing could be changed in the Godot Editor. From here on C# holds behaviour only: entities (Robots, buildings, Construction sites) and UI are authored as scenes, UI styling as a Theme, and tuning data (costs, HP, construction times, Robot stats, Goods) as custom Resources. Game code stays in C#; GDScript is for tool scenes only. The project is organised by feature rather than by file type.

The arena is deliberately left code-built, because it is to be replaced by a map generator.

The refactor is behaviour-preserving: no gameplay, tuning, visual or LAN-protocol change. The GdUnit4 suite and LAN loopback driver are the parity oracle and stay green after every step. It lands incrementally, one feature slice per issue and PR, under a tracking epic.

## Consequences

- Coding standards live in `CODING_STANDARDS.md` at the repo root, enforced mechanically where possible via `.editorconfig` and `dotnet format --verify-no-changes`.
- Asset generators that render code-built visuals must switch to rendering the authored scenes.
- Visual parity is judged by eye against a dedicated parity screenshot set (entities, HUD, screens, dialogs), captured from untouched code before the first move and re-captured by every slice that changes scenes or the theme.
- Every gameplay number lives in a Definition Resource or the match rules Resource, not in C#; arena constants are exempt until the map generator replaces them.

> Amended by ADR 0011: behaviour moves out of nodes into the Godot-free simulation library, while Resource authoring stays. ADR 0012 supersedes the navmesh-rebake and avoidance-mapping parts of ADR 0004 named above.
