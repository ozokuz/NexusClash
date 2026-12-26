# Short Economy and Long Combined: ideas

Ideas for the two match modes that come after Short Combat. The [spec](../../spec.md) says what is built: the modes and worlds as data, the shared Goods and their production, regrowing Deposits, neutral Units, Short Economy, and of Long Combined the hauling, roads, power, Tiers, people, Weather and offers. What was built differently is marked *As built* on the pages. The rest isn't decided. It extends [vision.md](../../vision.md) and [Faction and Hero ideas](../factions-and-heroes.md).

For easier reading, open [site/index.html](site/index.html) in a browser. After editing a file here, run `uv run docs/ideas/modes/site/build.py` to update it.

The whole set is about 100,000 words. The website's start page lists ten entries to read first, and every idea there has Keep, Maybe and Cut buttons and a list to copy.

| Page | What is in it |
| --- | --- |
| [Short Economy](short-economy.md) | The market, Shares and buyouts, Schemes, Patents, how a match runs |
| [Long Combined](long-combined.md) | Roads and hauling, power, food, shelters, colony Tiers, Victory conditions |
| [Production chains](production-chains.md) | Every shared Good, what makes it and what needs it |
| [Environments](environments.md) | Worlds, their Deposits, Weather and hazards |
| [Research](research.md) | How research works, and the shared technologies |
| [Map events](map-events.md) | Objectives and events in both modes |
| [Glades](glades.md) | What is hidden on the Map, and the choices it offers |
| Faction economies [1](faction-economies-1.md), [2](faction-economies-2.md), [3](faction-economies-3.md), [4](faction-economies-4.md) | For all 42 Factions: chain, logistics, technologies, Scheme and Short Economy play |

## Shared ground

All pages use these names and rules. Numbers are placeholders that show proportions, not balance.

### The two modes

| | Short Economy | Long Combined |
| --- | --- | --- |
| Length | 20 to 30 minutes | 90 to 150 minutes |
| Goods live in | One Stockpile per Side | Each building's own inventory, moved by hauling |
| Fighting | None. No Unit can be attacked | Short Combat, slightly slower |
| Money | **Credits**, from the shared market | Credits exist only for trade between Sides and with Traders |
| Growth | Buy buildings and claims, float a debt | Four colony **Tiers** |
| Technology | **Patents**, auctioned | A research tree |
| Weather | One forecast shock at a time | A repeating **Weather cycle** |
| Hidden places | Race to claim a Glade | Explore a Glade with a crew |
| You win by | Buying every rival out | The Victory conditions the Host turned on |

### Short Economy terms

- **Credits:** the money of the market. Not a Good, so it can't be carried. The Gilded Mire's Coin is a Good and something else.
- **Market:** one price per Good for everyone. Buying raises it, selling lowers it.
- **Shares:** each Side is split into ten. Rivals can buy them. A Side starts with four of its own. Whoever holds six starts a Final Call and, if nobody stops it, buys that Side out.
- **Debt:** a Side may go below zero Credits. Debt costs interest and makes its Shares cheap.
- **Claim:** the right to put a building on a Deposit or spot. Claims are scarce and are the main limit on growth.
- **Scheme:** a one-use dirty trick bought at the **Back Market**, such as a strike or a false shortage. It never destroys anything for good.
- **Patent:** a technology only one Side can hold, sold at auction.

### Long Combined terms

- **Tier:** how far a colony has grown: **Outpost**, **Settlement**, **Town**, **Capital** (I to IV). Upgrading the HQ needs Goods and met Needs, and unlocks buildings and research. A Faction may call its Tiers something else.
- **Needs:** what living Units want: food, shelter and, from Tier II, comforts. Clankers and other non-living Factions replace them with power or upkeep of their own.
- **Hauling:** carrying Goods from one building's inventory to another. Workers do it on foot, **Carts** do it better on roads.
- **Roads:** Dirt, Paved and Rail-bed, in rising speed.
- **Power:** made by Generators and carried by Pylons. It is a network, not a Good.
- **Weather cycle:** **Calm**, then **Omen** (a warning, with the coming hazard named), then **Storm**. About ten minutes in all. Each environment has its own Storm.
- **Knowledge:** what research costs. It is made by study buildings and by discoveries, and can't be traded.
- **Breakthrough:** a task that halves the cost of a technology, such as "survive a Storm with no losses".
- **Glade:** a hidden place on the Map. **Quiet**, **Perilous** or **Forbidden**, with rising danger and reward.
- **Traders:** neutral visitors who buy and sell at the edge of the Map.

### Goods

Wood, Ore, Crystal, Metal, Ammo and Mana are in the game today and keep their recipes. The rest are new, and only appear in Short Economy or Long matches.

| Step | Goods |
| --- | --- |
| Raw, Forest World | Wood, Ore, Crystal, Stone, Clay, Coal, Berries, Meat, Herbs, Water |
| Raw, grown on a farm | Grain, Fibre |
| Raw, Mineral Planet | Ice, Salt, Sulphur, Gas, Petrified Wood, and Ore, Crystal and Stone |
| Simple | Planks (Wood), Bricks (Clay + Coal), Metal (Ore + Wood), Cloth (Fibre), Rations (any raw food), Paste (Salt + Water, the food of worlds without soil) |
| Skilled | Tools (Metal + Planks), Glass (Stone + Coal), Bread (Grain + Water), Medicine (Herbs + Glass), Parts (Metal + Crystal), Ammo (Metal), Mana (Crystal) |
| Fine | Steel (Metal + Coal), Instruments (Glass + Crystal), Clothes (Cloth + Herbs for dye), Engines (Steel + Parts) |
| Wonder | Nexus Cores (Engines + Instruments + Mana) |

Substitutes: Ice melts into Water. Gas or Sulphur burns wherever Coal does. Petrified Wood can be cut into Planks, slowly. By-products and luxuries: Slag, Sawdust, Manure, Brandy, Fizz and Jewels.

Short Economy uses fewer Goods. Bricks, Cloth, Steel, Bread, Meat, Clay, Water, Ammo and Mana don't exist on its Market, and five recipes are different. The table is in [Production chains](production-chains.md#short-economy-and-long-side-by-side).

Faction Goods such as Honey, Timber or Scrap are described with their Faction. Two names changed to avoid a clash with shared words: the Kilnborn's living clay is **Old Clay**, and what the Aeonshell owe is **Owed Goods**, not Debt. [Faction and Hero ideas](../factions-and-heroes.md) still uses the old names.

### Research branches

**Industry**, **Logistics**, **Survival**, **Exploration** and **Statecraft**, each with technologies at Tiers I to IV. A Faction replaces some shared technologies with its own.

### Victory conditions in Long matches

**Conquest** (last Team with an HQ), **Nexus** (finish and hold a Wonder built from Nexus Cores), **Prosperity** (keep a large Capital content through several Storms), **Renown** (win over neutral settlements and events) and **Discovery** (finish the last research). The Host turns each on or off, and can set a time limit that ends in a score.

## Pictures

Everything under [art](art/) comes from scripts: `models.py` in each folder for the Blender models, `icons.py` for the icons. `docs/ideas/modes/art/render.sh docs/ideas/modes/art/<section>/models.py <name>` renders one again, and the `.blend` files are in each `blend` folder. The models are concepts for judging shapes and style, like the ones for the Factions and Heroes. Nothing in the game uses them.
