---
status: accepted
---

# A Hazard is data with one rule per effect, and being inside is one thing

A **Match mode** can have a **Weather cycle**, and each **Environment** says what its **Storm** does. Ten worlds are planned with about ten **Hazards**, and later tickets add cover, hurt people, other Sides' **Shelters** and more places to be inside.

**The mode owns the clock, the world owns the Storm.** `WeatherRecord` on the mode has the lengths of the phases, `StormRecord` on the Environment the strength and a list of `HazardRecord`. A Hazard is a set of effects with numbers (harm, mud, strikes); an effect with no number isn't there. The simulation has one rule for each effect and knows no Hazard by name, so a new world is data and a new effect is one field and one rule. A world without a Storm has no cycle, not even in a mode with a clock.

**Every Storm follows from the Map seed and its number.** `StormPlan` answers the wind and where strike *n* comes down without keeping any state, so nothing about coming Storms has to be saved, sent or guarded: the view only decides what its viewer may know.

**Being inside is what crews already had.** A Unit in a Shelter is inside a building like a crew member, with a `RefugeState` that says it only waits there and what it did before. Leaving, evacuation, dying with the building and the interior view are shared. A place to wait in is a field of the building's data (`ShelterRecord`), so any building can have some; only an HQ gets its number from the mode.

## Consequences

- Cover by area answers in one method (`Match.IsCovered`), for people and **Carts** alike.
- A strike looks for its target when it comes down, so building something taller during the Omen changes what is hit, and the marks follow.
- The clock is the same for all, but the phase a viewer sees isn't: a Side with a **Weather Vane** is in the Omen earlier. Code that acts for a Side asks `Match.PhaseFor`, never the clock.
