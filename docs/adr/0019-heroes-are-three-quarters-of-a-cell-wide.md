---
status: accepted
---

# Heroes are three-quarters of a Build grid cell wide

[ADR 0016](0016-robots-are-half-a-build-grid-cell-wide.md) caps every **Unit** at half a **Build grid** cell wide (0.5 m, radius 0.25 m) so crowds move cleanly through one-cell gaps between flush buildings, and leaves wider unique Units as a deliberate future exception. We grant that exception for **Heroes**: a Hero may be up to 0.75 m wide (radius 0.375 m).

## Considered Options

- **Keep Heroes at 0.5 m wide.** Avoids any special case in avoidance or tests, but makes a Side's unique centerpiece Unit blend into groups of standard Combat units.
- **Make Heroes a full cell wide (1.0 m).** Gives maximum visual weight, but reintroduces the corridor-jamming failure mode of ADR 0016 (#47) where a Unit can barely enter a one-cell gap.

## Consequences

- Standard Units stay at most 0.5 m wide (radius 0.25 m); the size test enforces 0.5 m for standard Units and 0.75 m for Heroes, so any wider Unit still fails the test on purpose.
- A 0.75 m Hero passes through a one-cell gap alone with other Units following behind it, though nothing can pass beside it in the gap.
- Terrain erosion stays at 0.5 m (`MapTerrain.AgentRadius`), which already leaves clearance for a 0.375 m radius against **Cliffs** and the **Map** edge.
- **GLOSSARY.md**'s **Unit** entry notes that standard Units are at most half a cell wide while a **Hero** may be wider.
