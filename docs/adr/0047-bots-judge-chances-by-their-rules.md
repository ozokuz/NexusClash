---
status: accepted
---

# A Bot judges Glades, Map events and peoples by their rules, and never by their names

A **Glade**, a **Map event** and a neutral people are each a list of parts: a contest or a danger, prices, answers, wishes and effects ([ADR 0040](0040-a-map-event-is-data-made-of-a-contest-and-effects.md), [ADR 0046](0046-a-people-is-wishes-and-gifts-and-a-story-outlives-its-owner.md)). The content grows by new combinations of those parts. A Bot that knew the entries would need code for each new one.

**A Bot reads the parts.** `EffectWorth` says what an effect is worth to whoever gets it, in **Credits**, and below zero when it hurts. What is given to a rival counts as a part of that the other way round. What a contest takes is judged by its kind, such as `CutSeam` or `HoldGround`. So a new entry made of parts that exist needs no Bot code, and a new kind of part needs one more case. `BotNamesNothingTests` fails when the name of an entry stands in the code of the Bots.

**It pays with what its people would have done instead.** A chance costs the walk, the work, the Goods and the danger. In Long Combined each Worker's minute has a price; in Short Economy the **Market** gives it. The Bot goes when the gain is larger than the cost by a margin.

**It knows what its Side knows.** The code of the Bots reaches these things only through the views that a player's screen is drawn from, `Contest.View` and `Match.GladeKnowledge`. Of a Glade that is still closed it takes the average of all the contents that fit its white stones, its ring and, for one that reads signs, its second sign. The test plays the same Glade twice with different contents and compares every **Order** up to the opening.

**What it knows goes into the sum as it is now.** Once its Side sees what is in a Glade, the Bot reckons with the time that somebody who moved in costs, with a Prize only until somebody has it, with a **Cover** that closes behind its crew, and with less where a rival has the twin. Until then all of these are left out, and two Glades that look alike get the same Orders. **Relics** and buildings on emptied Glades are read in the same way, by the power or the recipe they have.

**Characters and levels are the same Bot with other numbers.** `BotDaringRecord` holds how much danger it dares, whether it reads the second sign, how much it overlooks, how long it thinks, how many hands it risks, and how much it wants **Renown**. The characters of Short Economy have one each. Long Combined has levels: Easy, Normal and Hard. A lower level gets nothing less and nothing later than a higher one: it only thinks worse.

**Whoever is away is away for all of the Bot.** Workers at a Glade or an event are kept from the directors that run the base (`BotWorld.Abroad`), and one who went to breathe, eat, charge or hide is left alone until it comes back. A **Camp** at a Glade is built and left by the crew that goes there, never by the base.

**It never gives more than the prize is worth.** That also ends a bidding between two Bots. Food that its people need isn't for giving away.

We rejected a table of how good each entry is. It is simple and would be better tuned, but it has to be kept up for each new combination, and it tells a Bot things that nobody in its Seat could know. We also rejected trying out answers on a copy of the match: a copy holds the secrets.

## Consequences

- A Bot leaves some of it alone. It robs no wagons, because the loot is worth less than the Renown and the fight it costs. It makes no false complaints, because the court always finds out. It asks no people for a Shelter or a Guide, because its own people are home before a **Storm** and a Guide only shows places it does nothing at. It doesn't build the fort, because nobody would stand guard there.
- Bots study no technologies yet, so they can seldom build on an emptied Glade in a real match.
- A Bot can be wrong in the way a person is: it opens a Glade for what is usually in such a one.
- The values of things without a price, such as Renown, Knowledge or a new neighbour, are guesses in `short_economy_bots.tres` and `long_combined_bots.tres`, and are tuned with `tools/balance.py`.
- **Clankers** carry on roads only and Bots lay none to a Glade, so a Clanker Bot answers there only by force.
- What a Bot remembers isn't in a **Keyframe**. Its Orders are recorded, so a **Replay** needs nothing more.
