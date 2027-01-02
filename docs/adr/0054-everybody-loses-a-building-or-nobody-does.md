---
status: accepted
---

# Everybody loses a building or nobody does

A **Ring** could lie on a building ([ADR 0052](0052-deposits-that-come-are-announced-places.md)), and chance alone decided on whose. Over 5400 staged Storms on the Breaker Fields a player lost a building in 7.4 % of them, and in 96 % of the Storms that took anything one player lost while another did not. Everything else about a Storm is shared out evenly, so this was not. The same will hold for dunes that move over a base. The rule asked for: if one player's building would be destroyed, one of every other player's is hit as well, and that must not make it happen more often.

**It is settled when the places are laid.** They are drawn as before, once without regard to buildings. Say that *k* of the *n* players would lose one. Then the whole Storm is laid again in one of two ways: with the chance *k/n* each player loses exactly one, and otherwise nobody loses any. What one player has to expect stays *k/n*, so nobody is hit more often than chance alone would have hit them. Places that hit nobody stay as they were drawn.

**One each, of about the same worth.** The buildings are chosen so that the dearest costs at most one and a half times the cheapest, by what their cost is worth on the Exchange. Where there is no such choice, because somebody has nothing that may be hit, nobody is hit. HQs, what stands near them and anybody's last way out never count. Whoever is out of the match isn't counted either. The rings on buildings come down in the same tick, so that nobody can answer another's loss.

**Only what stood there first is balanced.** Once a ring is known, its player may build in it: the preview warns, and the loss is their own risk, which nobody else has to match. A Worker sent before the ring was known doesn't start such a building, and a building that went up in a ring its player could not know of is spared. Bots never build in one. Moving a building there is refused.

## Considered Options

- **Keep rings off every building.** Even, but a base would be safe ground, which ADR 0052 turned down.
- **Add a hit for each other player whenever one is hit.** Simple, and it multiplies the losses by the number of players.
- **Balance over several Storms.** Players see one Storm, not the sum. The one who loses a Smelter now has lost it now.
- **Refuse building in a ring, as before.** Then a ring closes ground for minutes. A wall or a cheap Station for those minutes is a fair gamble.

## Consequences

- `EvenLoss` holds the two decisions (whether, and which building of each) and knows nothing of wrecks. Whatever takes buildings by chance should ask it.
- It happens less often than before where players build close to their HQs, because then somebody usually has nothing that may be hit. In matches of Bots a player loses a building in 0.4 % of the staged Storms. `WreckLossTests` (Soak) measures it.
- Falls at fixed times and those that are sold lie on nobody's building.
