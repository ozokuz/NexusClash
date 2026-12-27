---
status: accepted
---

# A Glade is put together from parts by one set of rules

Two dozen **Glades** are soon known by heart. The ideas page asks for a generator that changes what the right answer is: other ground, a small extra, and one changed rule (a **Twist**). It also asks that this never makes nonsense, such as a Choice that nobody can pay.

**The Glades we wrote are the Centres, and stay playable as they are.** A mode has a `GladePartsRecord` beside its catalogue, with Twists, Tenants (who moved in), Grounds and Prizes. It says how many of a hundred Glades are put together. A mode without it has only whole Glades, and **Forbidden Glades** always are.

**A Glade in a match is a few ids.** `GladeParts` names them, and `WholeGlade.Of` puts the Centre together with them into an ordinary `GladeRecord`: another price, one more effect, one more Choice. All that reads what is inside asks `ContentOf`, so Bots, views and rules know new combinations without new code. The composed record follows from the ids alone. It is no state, and a **Keyframe** doesn't hold it.

**`GladeFit` alone says what goes together, and why not.** The generator asks it before it plants a Glade. A test over many Event seeds and `tools/list_glades.py` ask it again. What is about flavour is data: tags that clash, and values in points with a least and a most. The rest follows from what the parts do. For example a Cover that carries people never closes, and two creatures of different parts are never in one Glade, as those of a Glade follow one goal.

**A Sign is made last, from tags, and never names the Twist.** Each hint belongs to several Twists. A **Side** that listened at the edge gets the hint. The parts themselves are only in what is inside, so a **Guest** who doesn't know that gets nothing of them. A stone that fell over needs no hint: everybody at the edge sees it lie there.

**A Choice can belong to a Faction, by data.** Nobody else sees it. Rivals see that a **Camp** works at something. In a match without the Faction it isn't there at all.

**The Host remembers the last 20 Centres.** Its game writes them to its settings when a match is left. They go to `MatchStartSettings` and into the **Replay** beside the Event seed, and to nobody else. The ideas page puts them into the Match settings. Guests read those, and would know which places are less likely.

We rejected changing Glades while the match runs, with a hook for each Twist. Only what can't be said in a record has code of its own: two Glades that are one, a Cover that closes, and books that somebody read.

## Consequences

- A new Twist, Tenant, Ground or Prize is a few lines of a `.tres`, and each can be removed alone. A Twist that needs a new rule costs a field in `GladeTwistRecord` and a line in `GladeFit`.
- A Centre needs tags, a value and Choices marked gentle or rude, or some Twists never come with it.
- A Glade that closes keeps no way in. That is still no way that anybody had at the start of the match.
- With an Event seed that somebody typed the memory of the Host doesn't count, so the seed alone says what is there.
