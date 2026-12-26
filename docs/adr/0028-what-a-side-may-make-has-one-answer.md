---
status: accepted
---

# What a Side may make has one answer, asked only when something starts

What a **Side** may build or make depended on its **Faction** alone. With **Tiers** it also depends on how far its **HQ** has grown, and research (#132) comes next. The build bar, the placement check, recipes, roads, upgrades and **Bots** all need the answer, and the player needs the reason.

`BuildRights` answers it for one Faction in one **Match mode**: given an id and the Side's `SideProgress`, it returns a `Permission` with the `LockReason` and the Tier that opens it. The simulation asks through `Match.MayMake`, the HUD through `MatchController.MayMake`. A new kind of lock is one more field of `SideProgress` and one more `LockReason`, not another check at each caller. Buildings, **Units**, recipes, roads and the *Bigger* and *Cleaner* upgrades share one space of ids, so a Tier opens any of them with one list of words in its Resource.

**It is asked only when something starts**: a placement, an upgrade, a new queue entry or recipe. A Side that loses a Tier keeps what it has, and that goes on working. Asking every tick would switch half a colony off at the moment its HQ falls, which nobody could recover from.

**A Tier's needs are a list of kinds, and a kind nobody counts is met.** Food, beds, Storms and comforts arrive in later tickets. Each adds its count to `Match.ProvidedFor` and changes nothing else; until then the panel lists the need and it holds nobody up.

## Consequences

- An id opened by no Tier is open from the first one. A building left out of the lists by mistake is therefore available too early, not missing.
- A mode without Tiers has one `BuildRights` that knows only the Faction, so Short Combat and Short Economy play as before.
- The answer can depend on the place: around a colony (Daughter Colony, #193) its own Tier counts, and one technology more. A caller that knows where something starts passes the place; one that asks for the Side as a whole, such as the build bar, gets what is open anywhere.
