---
status: accepted
---

# Papers are Goods, one for each technology of a match

In Long Combined a **Side** can copy a **Paper** on a **Technology**, have it carried to an **Archive Vault**, sell it, and be robbed of it. So a paper has to be a thing in the world, and it has to say what it is about. A **Good** is a whole number of pieces that are all alike, and nothing about Goods knows more than an id and an amount.

**There is one Good for each technology.** The catalogue has a single entry, `paper`, with its icon, its hands and its weight. When `MatchDefinitions` are cut down to what a match can reach, that entry becomes one Good for each technology of the tree and of the Factions that play: `paper_on_waystations`, with `GoodRecord.PaperOn` naming the technology. Everything that moves Goods works for papers without knowing about them: trays, **Haulers**, **Lines**, **Raids**, **Crates**, Offers, the ledger, Keyframes and codecs. Nothing about Goods changed. They are still whole numbers that `FindGoodsError` adds up.

**What a paper says of a technology that isn't finished lies with the Side, not in the paper.** Two papers on the same technology are alike, so one can't be worth 30 Knowledge and the other 50. A Side notes how far it had come when it last wrote (`SideResearch.NoteCopied`), and the vault notes how far the copy it holds goes (`Keep`). As the vault can't tell which copy comes in, it credits each with the progress of the newest one written, which we accept: the difference is a few minutes of study. A vault that has an earlier copy asks for one more and uses up a piece when that comes (`GoodsFlow.Replaced`). To anybody else a paper is worth the same whatever was known when it was written, namely what **Hearsay** from one more Side is worth.

**Every gain and loss has a name.** `GoodsFlow` tells apart what was written, found, read, studied, tested, enjoyed and replaced.

We looked at three other ways:

- **Goods with a label**, an amount for each id and technology. Every store, haul, Cart, Offer, codec and reservation would carry a second key that only papers use.
- **Papers as things with ids of their own**, outside the Goods. They could say how far they go. But hauling, raiding, trading and the ledger would exist twice.
- **One Good "paper" that is about nothing**, where whoever reads one picks a technology. That is a currency for Knowledge, which this mode doesn't have on purpose.

**Samples** are one ordinary Good.

## Consequences

- A match has one more Good for each technology that everybody can learn and for each that a Faction in it has for itself. Papers stand behind all others, and `LocalStores` leaves them out of its walks until somebody has written the first. Whoever adds a loop over all Goods in a hot path should do the same.
- Two Sides may write papers on the same technology that can't be told apart. A Side therefore learns nothing from a paper on what it has written about itself, or it could teach itself.
- What a Faction has for itself can be written down and stolen, but nobody else learns from it.
- Lists of Goods for the player show one line for all papers, and the papers one by one where one of them is picked. An Offer steps in single pieces.
- Definitions name `paper` and never one of the papers. `MatchDefinitions.PaperOn(technology)` gives its id.
