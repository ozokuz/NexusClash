# NexusClash

A small real-time strategy game where **Sides** gather resources, build up their bases, and fight to destroy each other's HQs.

Pruned from RoboRTS's glossary; the roster ticket on this repo's map decides which terms stay and adds the rest.

## Matches

**Side**:
One player's part of a match: one **HQ**, one **Stockpile** and one **Unit cap**, controlled from one **Seat**. It plays one **Faction**. A Side that was bought out is a **Branch**, and its owner's Seat controls both.
_Avoid_: Player (when meaning the Side), faction (when meaning the Side), team (when meaning one Side)

**Neutral**:
What belongs to no **Side**: **Units** and buildings on the **Map** that can't win, lose or be counted, and take no **Orders**. They move, see, fight and die by the ordinary rules and wear no Side's colour. Each neutral Unit follows one goal, such as walking a route or guarding a place, and a click on it says which. Nobody fights one without an Order until it attacks their **Team**.
_Avoid_: Gaia, creep, NPC, wild

**Team**:
The **Sides** allied in a match. In 1v1 and FFA every Team has one Side; in 2v2 each Team has two.
_Avoid_: Alliance, side (when meaning the allied group)

**Faction**:
The people a **Side** plays, which decides what it can build, produce and start the match with. Two Sides can play the same Faction.
_Avoid_: Race, species, civilization

**Rule**:
The one thing that makes a **Faction** play differently from every other. The Faction picker gives it in one sentence.
_Avoid_: Mechanic, trait, gimmick

**Rule state**:
What a **Side**'s **Rule** has going right now, such as a sworn **Oath** with its progress and time left. Each part of it is public or private: every player sees the public parts, and only the Side itself and **Spectators** see the private ones. The HUD shows one's own in one place and the others' in another.
_Avoid_: Faction status, buff (when meaning a Rule state), resource bar

**Oath**:
A public promise a **Side** makes: to do something within a set time. A Side whose **Faction** swears is offered a few at a time once it has a building for it, the **Moot Stone** of the **Gorrakai**, and swears one of them. It is **kept**, which pays **Glory**, or **broken** once its time runs out, which weakens all its **Units** for a while.
_Avoid_: Quest, mission, objective, challenge, bet

**Swear**:
To choose one of the **Oaths** on offer. A **Side** has at most one sworn Oath at a time, and can't take it back.
_Avoid_: Accept, pick, activate

**Hoard**:
The **Goods** a **Side** leaves unspent in its **Stockpile**, added up by what each one weighs. A Good weighs more the more goes into it: a **Raw resource** 1, **Metal** and **Crystal** 3, and a Nexus Core most of all. Only a **Faction** with this **Rule** gains from it. Goods being carried or already paid for don't count. What is in it is private, but its **Hoard level** isn't.
_Avoid_: Treasury, bank, savings, wealth, treasure (that is only how it looks around the **HQ**)

**Hoard level**:
How strong a **Side**'s **Hoard** makes its **Units**, **Heroes** included: each level they deal more damage and take less. It follows the **Stockpile** at once, up and down. Everyone sees it as a **Rule state**, and around the Side's starting **HQ** once they have found that.
_Avoid_: Rank, tier, upgrade, veterancy, greed (that is one Hero's ability)

**Clankers**:
The **Faction** whose **Units** are **Robots**.
_Avoid_: Robots (when meaning the Faction), Clanker (when meaning one Robot)

**Elarans**:
The **Faction** whose **Units** are **Humans**. _Elaran_ is the adjective, as in "an Elaran building".
_Avoid_: Humans (when meaning the Faction), Elaran (when meaning one Human)

**Human**:
A **Unit** of the **Elarans**.
_Avoid_: Person, Elaran (as a noun)

**Snaggletooths**:
The **Faction** whose **Units** are **Goblins**. _Snaggletooth_ is the adjective, as in "a Snaggletooth building".
_Avoid_: Goblins (when meaning the Faction), Snaggletooth (when meaning one Goblin)

**Goblin**:
A **Unit** of the **Snaggletooths**.
_Avoid_: Snaggletooth (as a noun), greenskin

**Gorrakai**:
The **Faction** whose **Units** are **Orcs**. The name is also the adjective, as in "a Gorrakai building".
_Avoid_: Orcs (when meaning the Faction), Gorrakais

**Orc**:
A **Unit** of the **Gorrakai**.
_Avoid_: Gorrakai (when meaning one Orc), greenskin, brute

**Cinderhoard**:
The **Faction** whose **Units** are **Kobolds**. The name is also the adjective, as in "a Cinderhoard building".
_Avoid_: Kobolds (when meaning the Faction), Cinderhoards

**Kobold**:
A **Unit** of the **Cinderhoard**.
_Avoid_: Cinderhoard (when meaning one Kobold), lizard, dragonling

**Blackquill**:
The **Faction** whose **Units** are **Crows**, and whose **Rule** is to **Steal**. The name is also the adjective, as in "a Blackquill building".
_Avoid_: Crows (when meaning the Faction), Blackquills, pirates

**Crow**:
A **Unit** of the **Blackquill**.
_Avoid_: Blackquill (when meaning one Crow), raven, bird

**Combhold**:
The **Faction** whose **Units** are **Bees**, and whose buildings help their **Neighbours**. The name is also the adjective, as in "a Combhold building".
_Avoid_: Bees (when meaning the Faction), Combholds, the hive

**Bee**:
A **Unit** of the **Combhold**.
_Avoid_: Combhold (when meaning one Bee), insect, wasp

**Fill**:
What covers a large part of a **Map** and closes the way until somebody removes it, such as a forest or a field of rocks. The **Environment** says what its fill is, for each **Match mode**. Each piece is a **Deposit** and larger than those of a **Cluster**, but holds little or nothing. Whether **Stations** send **Workers** to it and whether it comes back depends on the fill, not on its **Good**. Where it hides what is behind it, one sees only a few metres in, unless from higher ground or from the air. Two **Units** on level ground that see equally far see each other through it or neither does, and whoever fires out of it shows for a moment to the **Side** it fires at. The **Host** picks how dense it is; where that much doesn't fit, the Map takes what fits. The Forest World is covered by its trees, the Mineral Planet by its rock, whose pieces join into one mass without gaps.
_Avoid_: Terrain, scenery (that is only drawn), **Obstacle** (nobody can remove one), **Thicket** (that closes a **Glade**)

**Wildlife**:
The animals of an **Environment**: neutral **Units** in groups that live on its **Map** from the beginning. Which there are, how many and what they leave depends on the Environment and the **Match mode**. They belong to nobody and attack no base for sport.
_Avoid_: Creeps, monsters, **Neutral** (that is anything that belongs to nobody)

**Animal habit**:
The one thing a kind of **Wildlife** does by itself, which players can learn and use. There are four: it defends its food, walks the same round, takes **Goods** that lie outside, or waits for those who pass alone.
_Avoid_: **Habit** (that is a **Comfort** people got used to), behaviour

**Nest**:
Where **Wildlife** that takes **Goods** brings them. They lie there as **Piles** for whoever comes.
_Avoid_: Lair, **Stockpile**

**Special place**:
A few pieces of a **Fill** on open ground that are worth moving for, such as a Petrified Grove. All **Sides** have about as far to one. **Workers** of a **Station** take it apart with care; those who **Clear** it are quicker and get something else or less. Every Side that has seen one has it marked on the Minimap.
_Avoid_: Landmark, **Glade** (that is closed and hides what it holds), **Cluster**

**Stump**:
The place a removed piece of a **Fill** left, where the piece comes back in time. Its time starts again whenever anybody on foot passes, and nothing comes back under a **Road**, a building or a stake, or where it would close the last way. Rocks leave none, and in Short Combat nothing comes back.
_Avoid_: Empty Deposit, hole

**Snowdrift**:
A piece of the **Fill** of the Long Frost. It holds nothing, hides what is behind it like a wood, and is quick to **Clear**. Only a **Storm** brings it back.
_Avoid_: Snow (that is only drawn), wall

**Frozen water**:
A pond or a sea under ice. One can walk over it, slower than on the ground unless a **Road** leads over it, and build nothing on it.
_Avoid_: Ice (that is a **Good**), lake, river

**Shear**:
To take the coat of an animal and leave it alive, as with a woolback for Fibre. **Workers** who stand near do it by themselves, once in each **Weather cycle**. A dead animal gives Meat and no coat.
_Avoid_: harvest, **Hunt**

**Shoot**:
What shows beside a **Stump** shortly before its piece comes back. It is in nobody's way.
_Avoid_: Sapling (that is planted), young tree (that stands there already)

**Clear**:
The **Order** for **Workers** to take away pieces of a **Fill**: one, all in an area, or all that a brush painted over. They begin with what they can reach and work inwards, and go on as their **Team** discovers more there. A **Construction site** or planned **Road** on such pieces is cleared the same way before it is built. Where nobody can walk to a site or to one of them, its Workers also cut a **Way**; a stake only goes where, as far as its Team knows, somebody can walk to one of them. What a **Team** is about to clear stays marked for that Team alone, until it is gone or the Order ends, or the site, stake or plan is cancelled. Whoever sees a piece that has been worked on is told how much of the work is done, in percent. In Short Combat Workers carry the **Good** home load by load: with full hands, or hands full of something else, a Worker brings that to the nearest building that takes it and comes back, while the piece stands as it left it; at a site the last load waits until the building is done. In the other modes each Worker keeps its first load. What nobody can bring anywhere, or in those modes has no hand free for, lies there as a **Pile** for a few minutes.
_Avoid_: Fell, mine, demolish (that is a building), **Assign to Station** (which takes pieces for their Good)

**Way**:
The known pieces of a **Fill** that the **Workers** of a **Construction site** clear to get to it, where nobody of its **Team** can walk there. It is the cheapest by what the Team knows, counting the walk and the clearing, from an **HQ** or, where the Workers who are selected can't get to its start, from where they stand. It belongs to the site: it is marked and counted before the building is placed, stays when the Workers leave, and goes when the site is cancelled. Sites may share pieces. It is found again when a piece nobody knew of closes it or a better one opens. It never leads through a **Glade**'s edge, a closed **Ramp** or another **Side**'s building. Where there is none, the building can't be placed there; where the last is lost, the Workers stop and their Team is told.
_Avoid_: Tunnel, path (that is how a Unit walks), **Road**

**Match mode**:
The rules a match is played by: how it is won, how **Goods** are stored and moved, and which shared buildings every **Faction** may place. The modes are Short Combat, Short Economy and Long Combined. The **Host** chooses one in **Match setup** from those that are offered.
_Avoid_: Game mode, Format (that is how many **Sides** play)

**Environment**:
The world a match takes place in: the Forest World or the Mineral Planet. It decides, for each **Match mode**, which **Raw resources** the **Map** has and how fast they are gathered, what **Fill** covers it, how many **Elevation levels** it can have, and how it looks. It can also swap one Good for another in every price, as Petrified Wood takes the place of **Wood** on the Mineral Planet in Long Combined. The **Host** chooses one in **Match setup**.
_Avoid_: Biome, world, theme, planet, Map (that is the terrain generated for one match)

**World modifier**:
A change to the **Environment** of one match that the **Host** chooses in **Match setup**, up to two at once. A **borrowed Storm** puts that of another Environment in place of its own, with what helps against it. In a **Second Spring** what was felled and hunted comes back twice as fast. On **Thin Ground** there are twice as many **Deposits** with half the **Yield** each. In **No Man's World** there are no **Traders**, no neutral peoples and nobody who comes with a **Map event**. With a **Silent Omen** each **Storm** is one of three, and the **Omen** doesn't say which. **One Vein** puts all of one **Raw resource** into a single huge **Cluster** in the middle of the **Map**. Only those that would change something are offered.
_Avoid_: Mutator, cheat, difficulty, variant

**Format**:
How many **Sides** a match has and how they form **Teams**: 1v1, 2v2, FFA with three Sides, or FFA with four. The **Host** chooses it in **Match setup**.
_Avoid_: Mode, game mode (see **Match mode**)

**Seat**:
The place for one **Side** in **Match setup**, taken by the **Host**, a **Guest** or a **Bot**. During the match it gives the **Orders** for that Side and for its **Branches**.
_Avoid_: Slot

**Defeated**:
Out of the match: a **Side** is Defeated when it has no **HQ** left or it **surrenders**, and everything it still has is destroyed. In a **Match mode** with **Buyouts** losing the HQ decides nothing: a Side is Defeated when it is bought out, and lives on as a **Branch**, or when it surrenders. A **Team** loses when all its Sides are Defeated; the last Team left wins.
_Avoid_: Eliminated, dead, knocked out

**Draw**:
The end of a match with no winner: the HQs of the last **Teams** standing are destroyed in the same simulation tick. At a **Closing Bell** it is two Teams with the same highest **Worth**. **Sides** **Defeated** in the same tick share a placing.

**Spectator**:
Someone watching a match without controlling a **Side**: a **Host** or **Guest** who takes no **Seat**, a player whose Side is **Defeated**, or anyone watching a **Replay**.
_Avoid_: Observer

**Replay**:
A recording of a finished match that can be watched again as a **Spectator**.

**Solo match**:
A match in which the **Host** is the only human; every other **Seat** is a **Bot**. With no Seat for the Host, the Host spectates the Bots.
_Avoid_: Singleplayer

**LAN match**:
A match that one or more **Guests** join over the local network, to take a **Seat** or to spectate. The **Host** shares their LAN address with the Guests.
_Avoid_: Multiplayer

**Match setup**:
The screen before every match, where the **Host** chooses the **Match settings** and starts the match. In a **LAN match**, the **Guest** sees the same screen but cannot change anything.
_Avoid_: Lobby, pre-game

**Match settings**:
The choices that shape a match before it starts: its **Match mode**, its **Environment**, its **Format**, who takes each **Seat**, and how many resources are available at the start and on the map. A **Match mode** can have settings of its own, such as the **Match length** in Short Economy, and hide those that mean nothing in it. They apply equally to every **Side**.
_Avoid_: Options, game settings (those are the player's own settings such as graphics and audio)

**Map settings**:
The **Match settings** that shape the generated **Map**: its shape and size, **Elevation levels**, **Obstacles** and **Clusters**.

**Map preset**:
A named set of **Map settings**. It works in every **Environment** and doesn't name one. Some come with the game and can't be changed; the **Host** can save their own.

**Match preset**:
A named set of the **Match settings** other than the **Map settings**, **Format**, **Seats** and **Map seed**. It names the **Map preset** to use with it. The **Host** can save their own.
_Avoid_: Profile, template

**Hidden map**:
A **Match setting** that keeps the **Map** preview out of **Match setup** for both players, so the players go into the match without having seen the map. The **Map seed** stays visible.
_Avoid_: Blind map

**Map preview**:
The picture of the generated **Map** in **Match setup**, drawn like the Minimap with the whole **Map** revealed. It follows every change to the **Map settings** and the **Map seed**; **Hidden map** hides it.

**Match length**:
The **Match setting** for when the **Closing Bell** rings, in a **Match mode** that has one.
_Avoid_: Time limit, duration

**Opening Credits**:
The **Match setting** for how many **Credits** each **Side** starts with, in a **Match mode** with a **Market**. It takes the place of **Starting resources** there.
_Avoid_: Starting money, start capital

**Starting resources**:
The **Match setting** for how much of its **Faction**'s opening **Goods** each side's **Stockpile** holds when the match starts.
_Avoid_: Starting money, starting cash

**Host**:
The player who creates a match in **Match setup** and runs it, either taking a **Seat** or spectating. In a **Solo match**, the human player is the **Host**.

**Guest**:
A player who joins the **Host**'s **LAN match**, either taking a **Seat** or spectating.

**Bot**:
A computer-controlled **Side**. It plays by the same rules, buildings and **Units** as a human.
_Avoid_: AI, mirrored AI, CPU, computer

**Character**:
How a **Bot** plays a **Match mode** that is won on the **Market**: how much **Debt** it dares, when it buys rivals out and what it signs. The **Host** picks one for each Bot's **Seat** in **Match setup** or leaves it to chance, and everyone sees its name: Miller, Shark, Gambler or Gossip. In Long Combined a Bot has a **Level** instead.
_Avoid_: Personality, difficulty, profile

**Level**:
How well a **Bot** judges **Glades**, **Map events** and neutral peoples in Long Combined: Easy, Normal or Hard. The **Host** picks one for each Bot's **Seat** in **Match setup** or leaves it to chance. No Level gets more Goods or sees more than another.
_Avoid_: Difficulty, **Tier** (that is a colony's)

**Surrender**:
Conceding defeat for one's own **Side**. Leaving a **LAN match** while playing a **Seat** counts as a surrender. During a **Final Call** on the Side it completes the **Buyout** at once.
_Avoid_: Forfeit, concede, resign

## Goods

**Good**:
Any item that can sit in a building's inventory and be carried by a **Unit**.
_Avoid_: Item, resource (when meaning any good), material

**Raw resource**:
A **Good** that **Workers** gather from **Deposits** on the map, such as **Wood**, **Ore** or **Crystal**. The **Environment** says which ones a **Map** has. The others are Stone, Clay, Coal, Berries, Herbs, Water, Ice, Salt, Sulphur, Gas and Petrified Wood, which have Deposits, and Meat, Grain and Fibre, which have none yet. No **Faction** needs them by itself, so they are only in a match whose **Environment** or mode brings them.
_Avoid_: Natural resource, raw material

**Step**:
How far a **Good** is from the ground: a **Raw resource**, then Simple, Skilled and Fine Goods, each made from those before it, and last a Wonder. **By-products**, **Luxuries** and the Goods of a single **Faction** each stand beside these. The panel of the **Stockpile** lists them in this order.
_Avoid_: Tier, level, stage

**By-product**:
A **Good** that a building makes beside the one it is run for: Slag, Sawdust or Manure.
_Avoid_: Waste, side product, secondary output

**Luxury**:
A **Good** that nothing needs, made to please or to trade: Brandy, Fizz or Jewels.
_Avoid_: Treat, delicacy

**Wood**:
A **Raw resource** used in construction and as fuel to refine **Metal**. The **Elarans** also use it to **Retrain** **Guards**.

**Ore**:
A **Raw resource** used in construction and refined into **Metal**.

**Crystal**:
A **Raw resource** used to manufacture **Robots**, **Retrain** **Mages** and make **Mana**. It is scarcer than **Wood** and **Ore**.

**Metal**:
A **Good** refined from **Ore**. It is used to manufacture **Robots** and **Ammo**, and to **Retrain** **Guards** and **Mages**.

**Ammo**:
A **Good** made from **Metal** and consumed when **Combat robots** and **Turrets** fire.

**Mana**:
A **Good** made from **Crystal** and consumed when **Mages** and **Arcane Towers** fire. The **Elarans** use it where the **Clankers** use **Ammo**.
_Avoid_: Energy, magic

**Embers**:
A **Good** made from **Wood** and **Crystal** and consumed when **Ember Priests** and **Ember Spitters** fire. The **Cinderhoard** use it where the **Clankers** use **Ammo**.
_Avoid_: Fire, coal, ash, cinders

**Glory**:
A **Good** a **Side** gets by keeping its **Oaths**, and from **Warmother Ursha** for the enemies she defeats. Nobody can gather, carry or make it. The **Gorrakai** turn fighters into **Elites** with it.
_Avoid_: Honour, fame, points, score

**Shinies**:
A **Good** of the **Blackquill**, which **Stolen Goods** they have no use for become. The **Crew** of a **Fence's Stall** also trades **Crystal** for it. **Hookblades**, **Hook Towers**, **The Wrecked Prow** and **The Back Room** cost it. The word is always plural.
_Avoid_: Shiny, coins, gold, treasure, loot

**Honey**:
A **Good** of the **Combhold**, got by **Gathering around a Deposit** at a **Honey Press**. It pays for fighters, **Hex Hives** and new **Workers**, and **Sting Posts** fire it.
_Avoid_: Nectar, food, wax

**Stockpile**:
A side’s shared supply of **Goods**. Deliveries to its **Resource Stations** enter this supply. In a **Match mode** with a **Market** it has room for a limited amount of each Good, which each **Warehouse** adds to, and what doesn’t fit is sold at once. In Long Combined there is none: each Good lies in an **In-tray**, an **Out-tray** or a **Depot**, and the numbers at the top of the screen add these up.

**Depot**:
A building that holds a limited mix of **Goods** of any kind, in a **Match mode** without a **Stockpile**. An **HQ** is one too. Whatever stands in its **Depot circle** belongs to it: its **Haulers** serve it, and what it does that costs Goods, such as **Retraining**, is paid from there. It keeps some of its room for each Good that comes to it again and again, so that no Good crowds out the others.
_Avoid_: Warehouse (that adds room to a Stockpile), storage, storehouse

**Front**:
What a **Depot** is set to near a fight: its **Haulers** bring what fighters fire first, then what they eat, then everything else, and may take it from another Depot nearby. A **Front Depot** is a small, cheap one that is set to it from the start. An **HQ** can't be.
_Avoid_: Forward base, supply base

**Depot circle**:
The ground a **Depot** or an **HQ** serves. A building stands in the circle of the nearest one that reaches it, and in no other. A building in none has a grey hook over its door, and nobody hauls for it.
_Avoid_: Range, radius, district, zone

**Hauler**:
A **Worker** without an **Order** who carries **Goods** between a **Depot** and the buildings in its **Depot circle** by itself. A Side sets how many each Depot may have. The Depot takes them from the Workers who stand idle in its circle, and any Order takes them away again.
_Avoid_: Porter, carrier (that is whoever has a **Haul**), logistics worker

**First call**:
The flag on the one building of a Side that **Haulers** fill before any other, in a **Match mode** without a **Stockpile**.
_Avoid_: Priority, favourite

**Reason**:
Why a building stands still, told as a chain in a **Match mode** without a **Stockpile**: each step names what is behind the one before it, and the last one is the **Cause**. A sign over the building shows the first step.
_Avoid_: Status, error, block, warning

**Cause**:
The last step of the chain of **Reasons**: where something can be done. Many buildings may stand still for one Cause.
_Avoid_: Root cause, bottleneck

**Alarm**:
A **Cause** that stops buildings of a Side until somebody does something about it. A panel shows at most five, the one that stops the most buildings first, and that one also has a notice line.
_Avoid_: Alert (that is an attack on an **HQ**), notification

**In-tray**:
The small store a building works from, in a **Match mode** without a **Stockpile**. It takes only what the building uses: the inputs of its recipe, the cost of the **Units** it is about to make, or a **Turret**'s **Goods** to fire.
_Avoid_: Input, input buffer, inventory

**Out-tray**:
The small store a factory puts its product in, and a **Resource Station** what is gathered for it, in a **Match mode** without a **Stockpile**. When it has no room for another batch the factory stops.
_Avoid_: Output, output buffer

**Tray size**:
How much a building keeps in its **In-tray** and **Out-tray**, which its player chooses: Lean, Normal or Hoard. More lasts longer without deliveries, and more is lost when the building is destroyed.
_Avoid_: Stock level, buffer size, Hoard level (that is a **Faction**'s **Rule**)

**Bill**:
The **Goods** a **Construction site** or an **HQ** on its way to the next **Tier** needs, in a **Match mode** without a **Stockpile**. They have to be brought to it. **Workers** can build a site only as far as what is there goes; an HQ grows only once everything is there. A line of an HQ's Bill may offer a choice of Goods to pay it with, which the player can change until it is paid.
_Avoid_: Price, cost (when meaning what still has to be brought)

**Haul**:
One load on its way from one building to another. The **Goods** and the room for them are both reserved before whoever carries it takes a step.
_Avoid_: Delivery, trip, job, transport

**Deposit**:
A single source of one **Raw resource** on the map, worked by **Workers** until it runs out. In Short Combat every Deposit is finite. In Short Economy and Long Combined, living Deposits (**Wood**, Berries, Herbs and Meat) grow back, and Water and Gas are steady: they never run out, but give only so much a minute. An emptied living Deposit is gone for a long while and then comes back small, once no building, no stake and no **Unit** is in its place. A piece of a **Fill** leaves a **Stump** instead, with rules of its own. Where ground takes **Claims** it also waits while it would close the last way between two HQs. How it looks depends on the **Environment**: on the Mineral Planet, petrified trees are Wood Deposits, and they never grow back.
_Avoid_: Node, field, vein

**Gas Vent**:
A **Deposit** of Gas. In Short Combat nobody gathers from it. It is a place to build: a building with a **Recipe** for it may stand on it, has to cover it whole and then runs that Recipe, which needs no **Wood**. No other building may be placed there.
_Avoid_: Geyser, gas node

**Yield**:
How much **Raw resource** a **Deposit** holds. It runs down as **Workers** gather from it, and refills over time where the Deposit grows back: slowly while less than a third is left, faster above that. An **Environment** can give its Deposits another one than is usual for their **Good**.

**Pile**:
An amount of one **Good** lying on the ground, such as **Scrap** from a wreck. **Workers** whose **Faction** gathers that Good carry it off to the building that takes it. A Pile that nobody empties disappears after a while. Anyone who has it in sight sees it, whichever **Side** it came from. In a **Match mode** without a **Stockpile** most Piles are **Crates**.
_Avoid_: Deposit (that is a source of a **Raw resource** placed with the map), loot, drop, corpse

**Crate**:
A **Pile** in a **Match mode** without a **Stockpile**: **Goods** that fell out of a building, a **Cart** or somebody's hands. A destroyed building or Cart leaves a part of what it held; a building taken down and whoever dies carrying something leave all of it. **Haulers** fetch those in their **Depot circle** by themselves, and any **Worker** or fighter of any **Side** takes an armful by **Order**. What nobody takes is gone after a while.
_Avoid_: Loot, drop

**Raid**:
Fighters sent to **Steal** in a **Match mode** without a **Stockpile**, where every one of them can. Each takes one armful from a tray, a **Depot**, a **Waste heap** or a **Cart** of an enemy, or a **Crate**, and brings it to the nearest Depot of its own **Side** by itself, slower than it came. It doesn't go back for more. The owner's **Team** is warned when a robbery begins.
_Avoid_: Theft, heist; attack (that is meant to destroy)

**Steal**:
A looping **Order** for a **Unit** that can: it takes **Goods** out of an enemy **Side**'s **Stockpile** at one of its buildings and carries them home, again and again. At a **Resource Station** it takes the **Raw resource** gathered there, at a factory its product, and at an **HQ** whatever the Side has most of. It has to stand beside the building for a few seconds without being hit first, and only a few Units can rob one building at once. Nobody can steal in a **Match mode** without combat. Without a **Stockpile** it is the Order for a **Raid**, and only a **Unit** that lives by stealing goes again and again.
_Avoid_: Loot, raid (when meaning the Order), pickpocket, capture

**Stolen Goods**:
**Goods** a **Unit** took with a **Steal** Order and still carries. They belong to neither **Stockpile** until it brings them to an **HQ** of its own **Side**, or to another building that takes them. If it dies on the way they go back to the Side they were stolen from. A Good its **Faction** doesn't use is delivered as another one instead, one for one. In a **Match mode** without a **Stockpile** they stay what they are, and fall as a **Crate** when the Unit dies.
_Avoid_: Loot, plunder, booty, cargo (when meaning Goods that were stolen)

**Scrap**:
The **Good** left in a **Pile** where a **Unit** or building is destroyed near a **Side** whose **Faction** lives off wrecks. Buildings leave a share of what they cost and Units a share of theirs. Taking a building down with **Deconstruct** or **Demolish** leaves none. The **Snaggletooths** build and **Retrain** with it, and their rockets use it up. They also make it from **Wood** and **Ore**.
_Avoid_: Metal (when meaning Scrap), salvage, wreckage (when meaning the Good), debris

**Cluster**:
A group of **Deposits** of one **Raw resource** placed slightly apart from each other on the map.
_Avoid_: Patch, grove, vein, deposit (when meaning the whole group)

**Starter Cluster**:
A **Cluster** within easy reach of a side's **HQ** at the start of the match. Every side is guaranteed the same number of them, of each **Raw resource** that forms them. On the Mineral Planet those are **Wood** and **Ore**, but not **Crystal**. In the Forest World only **Ore**, as its **Fill** gives the Wood. The longer **Match modes** add Stone.
_Avoid_: Home Cluster

## Market

**Market**:
The trade in **Goods** that every **Side** of a match shares, in a **Match mode** that has one. Each Good has one price for everybody. The more of it is on its **Shelf**, the cheaper it is. A Good that is traded is on the Market from the start, even when no Side of the match can make it.
_Avoid_: Shop, bazaar, stock market

**Credits**:
The money of the **Market**. A **Side** gets them by selling **Goods**, keeping a **Contract** or trading with a **Trader**, and pays with them. Below zero they are its **Debt**. They are counted in hundredths and are not a Good.
_Avoid_: Gold, coins, cash

**Worth**:
What a **Side** would be worth if it were sold now, in a **Match mode** that has it: its **Credits**, what its **Stockpile** would bring at the **Exchange**, its **Claims** in use and part of what its buildings cost, minus its **Debt**, which counts more than once. **Goods** it holds on a **Loan** don't count, but the deposit does. Everyone sees the Worth of every Side. Only the Side itself and a **Spectator** see what it is made of.
_Avoid_: Value, score, net worth

**Debt**:
How far a **Side**'s **Credits** are below zero. A Side goes into Debt by buying on by hand, up to a limit that follows from what it owns, or because of **Upkeep** and **Freight**, which have no limit. Debt costs interest at every settlement. At the limit the Side can buy nothing by hand, and part of the **Goods** that come in is sold at once. What the Aeonshell owe is not Debt but **Owed Goods**, as they owe Goods and not Credits.
_Avoid_: **Loan** (that is of Goods), negative Credits, **Owed Goods**

**Share**:
One of the ten parts every **Side** is split into, in a **Match mode** that has them. The Side starts with some of its own and the rest are open, which means nobody holds them. Its price follows the Side's **Worth** and goes up with each one sold. Anyone can buy an open one, or take one from whoever holds it at a higher price, of which the holder gets a part and which it can't refuse. A holder can sell one back to the open ones. Everyone sees who holds which. Shares don't count towards the Worth of their holder.
_Avoid_: Stock, stake (that is a **Stake** on land), bond

**Dividend**:
What each **Share** pays a rival who holds it at every settlement: a part of what the **Side** got for **Goods** since the last one, at the **Exchange**, on a **Contract** or from a **Trader**. The Side pays it even when that takes it into **Debt**. Its own Shares and those a partner holds pay none.
_Avoid_: Interest, rent, payout

**Final Call**:
The time between a rival **Team** holding six **Shares** of a **Side** and the **Buyout**. Everyone sees the clock. It stops when somebody takes a Share away from the buyer, and another starts when the buyer has six again. Each one that another Team stopped makes the next on that Side shorter, and one that follows a shortest one goes on where that ended.
_Avoid_: Takeover, countdown, last call

**Buyout**:
The end of a **Final Call** that nobody stopped. The buyer gets everything the **Side** has: buildings, **Claims**, **Credits** or **Debt**, and the Shares it held in others. Other holders of its Shares are paid their price. The Side's **Contract**, **Loan**, trades **Over the fence** and places in a **Race** end.
_Avoid_: Takeover, merger, conquest

**Branch**:
A **Side** that was bought out and works for its owner. It keeps its **Faction**, people, buildings, **Stockpile** and **Lines**, uses its owner's **Credits** and **Claims**, and counts towards its owner's **Worth**. It takes **Orders** from its owner's **Seat**, but can't get new buildings or land, or make deals of its own on **Shares**, Contracts or Loans.
_Avoid_: Colony, subsidiary, vassal, puppet. Never use the bare word for a part of the tree of **Technologies**: that is a **Branch of research**

**Partner**:
Another **Side** of the same **Team** in a **Match mode** with **Buyouts**. Partners send each other **Goods** and **Credits**, their **Shares** of a rival count together, and they can't buy each other out. The **Seat** of one that was bought gives **Orders** for the other from then on, together with the Seat it started with.
_Avoid_: Ally (when meaning these rules), teammate

**Closing Bell**:
The end of a match in a **Match mode** with **Buyouts** when its time is up. The **Team** with the highest **Worth** wins. In the last minutes before it, taking a **Share** from a holder gets cheaper. When it rings follows from the **Match length**.
_Avoid_: Time limit, sudden death, overtime

**Exchange**:
The building near the middle of the **Map** where the **Market** is. It belongs to nobody, can't be damaged, and everyone knows where it stands. It keeps a small share of every sale.
_Avoid_: Market (when meaning the building), trading post

**Shelf**:
How many of one **Good** the **Exchange** has to sell. Buying takes from it and selling adds to it. What is on **Loan** can't be bought, but the price goes on as if it were there. A Shelf drifts back towards its normal amount, where the Good has its normal price.
_Avoid_: Stock, supply, inventory, **Stockpile** (that is a **Side**'s own)

**Upkeep**:
The **Goods** a **Side**'s **Units** use up once a minute in a **Match mode** with a **Market**. A living Side eats Rations first and Paste after them. What its **Stockpile** lacks is bought at the current price, even when the Side can't pay.
_Avoid_: Maintenance, wages, food

**Line**:
A standing **Order** to trade one **Good** on the **Market**: keep so many and sell the rest above a price, or buy up to so many below a price. A **Side** may have one of each per Good.
_Avoid_: Auto-trade, limit order, rule

**Ticker**:
The strip of news from the **Market** that every **Side** gets. It shows large trades in **Goods**, and every **Loan**, naming nobody but the reader, and every trade in **Shares** and what becomes of each **Contract**, naming who did it. A **Side** with a **Broker's Office** and a **Spectator** see every name. It also announces each **Trader**.
_Avoid_: Log, feed, notifications

**Back Market**:
The stall beside the **Exchange** that sells **Schemes**, a few at a time and the same to every **Side**. One that is bought is replaced after a while. The Side with the highest **Worth** pays more and the one with the lowest pays less. The **Ticker** says which Scheme was sold and never to whom.
_Avoid_: Black market, shop

**Scheme**:
Something a **Side** buys at the **Back Market** and uses once, by an **Order**: on a building (**Strike**, **Watchman**), on a **Good** (**False Shortage**, **Phantom Ship**), on a rival (**Planted Rumour**, **Leaked Books**, **Inspector**), on a **Stake** or a **Construction site** (**Forged Claim**), on a place on the **Map** (**Toll Gate**), on any Side (**Lost Paperwork**) or for itself (**Straw Buyer**, **Paid-up Policy**, **Lights On**, **Open Day**). A Side holds only a few, and only a **Spectator** sees whose they are. What one makes players see can be false, but nobody ever trades at a false price. What was bought while a Scheme or a shock moved its price is sold for no more than it cost. Most leave a **Tell**; those a Side plays openly leave none. A building or a Good that was hit is safe from others for a while, and a Side is safe from the same Scheme for longer.
_Avoid_: Card (when meaning only these), trick, **Ability** (that is a **Hero**'s)

**Tell**:
The trace a **Scheme** leaves, such as a brazier by the door, straw at the **Exchange** or a mistake in the news on the **Ticker**. A click on it has the sender **Exposed**, once. The victim can do that, or any rival of the sender where nobody was hit more than others. Nobody is told that news has a Tell: they have to look.
_Avoid_: Clue, evidence, hint

**Exposed**:
Said of the **Side** that used a **Scheme** when somebody found its **Tell** in time, or a **Watchman** caught it. Everyone reads its name on the **Ticker**, and it pays the finder what the Scheme had cost, on **Debt** if it must. The Scheme goes on, unless a Watchman stopped it.
_Avoid_: Caught, revealed

**Strike**:
A **Scheme** that stops one building of a rival that makes something. Its **Crew** stays outside until the time is up or the victim pays them. Its **Tell** stands there before the work stops.
_Avoid_: Attack, sabotage

**Watchman**:
A **Scheme** that guards one's own building and those of the same **Team** touching it, **Construction sites** too, until it has stopped one Scheme and had its sender **Exposed**. Rivals see its lantern only from near.
_Avoid_: Guard, shield

**False Shortage**:
A **Scheme** that hides much of one **Good**'s Shelf, so that it costs more for everyone. The hidden part can't be bought until it is "found", and then the Good is a little cheaper for a moment. Its **Tell** is a pile of painted crates at the **Exchange**.
_Avoid_: Corner, hoarding

**Phantom Ship**:
A **Scheme** that announces a **Trader** who never comes, which makes one **Good** cheaper for everyone, and dearer for a moment afterwards. Its **Tell** is in that news: there is no landing.
_Avoid_: Fake Trader

**Planted Rumour**:
A **Scheme** that has a paper write that a rival is in trouble. Its **Shares** cost less for everyone, but its **Worth** stays, and one bought then brings only that part of its price when it is sold. The rival can end it by opening its books: everyone reads its **Stockpile** for a while. Its **Tell** is the date of the paper, and only that rival can find it.
_Avoid_: Slander

**Leaked Books**:
A **Scheme** with which a **Side** reads a rival's **Credits**, **Stockpile**, automatic lines and Schemes for a while. Its **Tell** is a reading lamp at the rival's **HQ**.
_Avoid_: Spying, hacking

**Straw Buyer**:
A **Scheme** that has a gentleman do the next few trades for a **Side**. Nobody can read whose they are, not even with a **Broker's Office**, and **Shares** he buys show as his until the last trade. Its **Tell** is straw at the **Exchange** for a while after each one.
_Avoid_: Proxy, alias

**Forged Claim**:
A **Scheme** that puts a second **Stake** beside a rival's, or by its **Construction site**. No work starts or goes on there, and nobody can pull the real Stake out, until the time is up or one of the victim's **Workers** or **Heroes** has stood there long enough to read the false one aloud. A Hero is faster. Its **Tell** is that second Stake.
_Avoid_: Fake Claim, false deed

**Toll Gate**:
A **Scheme** that puts a barrier on a way. All **Freight** that passes it costs more, and the sender gets the difference. **Units** walk through it, so it closes no way. A Worker or a Hero of any rival who stands there long enough opens it for everyone. The keeper beside it is its **Tell**.
_Avoid_: Barrier, roadblock, tax

**Inspector**:
A **Scheme** that sends somebody to a rival's **HQ**, who takes one of the Schemes held there. Everyone reads on the **Ticker** which it was. When there is none the sender pays the rival. The rival sees the Inspector coming, which is its **Tell**, and can use its Schemes before.
_Avoid_: Auditor, police

**Lost Paperwork**:
A **Scheme** that stops all trade in the **Shares** of one **Side**, also the sender's own, for a short time. A **Final Call** on that Side stands still meanwhile. Everyone sees the closed window at the **Exchange**.
_Avoid_: Freeze, suspension

**Paid-up Policy**:
A **Scheme** that insures a **Side** for some minutes: the first time a rival's Scheme or a **Shock** closes one of its buildings it gets **Credits**, never more than the policy and that Scheme cost together. Everyone can read the brass plate at its **HQ**.
_Avoid_: Insurance (as a name)

**Lights On**:
A **Scheme** with which a **Side** has one of its own buildings work faster for a while and then close for a shorter one. Everyone who has found the building sees its lamps.
_Avoid_: Overtime, double shift

**Open Day**:
A **Scheme** that makes a **Side**'s own **Shares** dearer for everyone while all its buildings work slower. Whoever sells one meanwhile gets the usual price from the bank and the rest from that Side.
_Avoid_: Party, festival

**Auction House**:
The hall beside the **Exchange** that sells one lot after the other at times everyone knows: a **Patent**, and at some of them a **Claim** after it. Everyone sees the next lots. Bids are open and rise by steps, and each late one adds time for the next. The leading **Side** can't spend what it bid. The winner pays, on **Debt** if it must; half of it leaves the match, and the Sides of other **Teams** share the rest.
_Avoid_: Shop, bidding war

**Patent**:
A technology that only one **Side** owns, bought at the **Auction House**. It changes a rule for that Side and its **Branches** for as long as it is theirs. Everyone sees whose it is. It goes to the buyer when the Side is bought. A match never sells one that nobody in it could use. Some ask their owner to choose buildings or name a **Good**.
_Avoid_: Upgrade, research, card (when meaning only these)

**Licence**:
Leave to use a rival's **Patent**, for **Credits** that are paid when it is taken and again every minute. An owner has one at a time to give, only to a Side of another **Team**, and the offer is known only to the two. When either wants no more of it, it works until the next payment would be due. It also ends when it isn't paid, and at once when either Side of it is bought.
_Avoid_: Rent, lease, **Loan** (that is of **Goods**)

**Shock**:
Weather of an **Environment** that hits the whole Market for a short time: some **Goods** come in slower or not at all, and prices move. Everyone gets a **Forecast** of it. It is **mild** or **hard**, and nobody is told which before it hits, except a **Side** that paid to read the Forecast. Two are never on at once, and none comes near the **Closing Bell**.
_Avoid_: Event, disaster, **Storm**, **Hazard** (those are of a **Match mode** with a **Weather cycle**)

**Forecast**:
The news of the next **Shock**: which one, and when it hits, but not how strong it is. A **Side** can pay **Credits** to read the strength. Everyone sees that it paid, not what it read.
_Avoid_: **Omen** (that comes before a **Storm**), warning, prediction

**Cover**:
What a **Side** pays a few **Goods** for to have one of its buildings work through the current or the next **Shock**. Everyone who sees the building sees it. It is gone when that Shock ends.
_Avoid_: Shield, shelter, protection

**Weather Vane**:
A building with one **Worker** inside that gives its **Side** and its **Branches** each **Forecast** earlier than the others get it. In a **Match mode** with a **Weather cycle** it gives them the **Omen** earlier, and tells how strong the next **Storm** is. Nobody else is told that they have it.
_Avoid_: Weather station, radar, tower

**Contract**:
An offer on the board beside the **Exchange** to pay a fixed price for an amount of one **Good** by a certain time. One **Side** signs it, and everyone sees who. A Side that lacks the Goods when it is due pays a penalty. A Side can have one at a time.
_Avoid_: Quest, job, order (that is an **Order**), deal

**Trader**:
A skyship that comes for a short time, belongs to nobody and trades a limited amount of one **Good** at a fixed price. Everyone is told a minute before what it wants or brings and at which **Landing**.
_Avoid_: Merchant, caravan, the **Exchange**

**Landing**:
A place on the **Map** where a **Trader** may land, chosen when the match starts so that every **Side** has about the same way to it. Nothing can be built there.
_Avoid_: Dock, harbour, landing zone

**Bill**:
The paper a **Worker** carries to a **Trader**, good for a few **Goods**. The Goods and **Credits** move when it is stamped, one Bill at a time.
_Avoid_: Ticket, receipt, cargo

**Race**:
Sending **Workers** to a place where there is a limited amount to be had, such as a **Trader**. They are served in the order they arrive. A **Hero** counts as more than one Worker. Everyone sees how many each **Side** has sent.
_Avoid_: Queue (when meaning the whole race), rush

**Broker's Office**:
A building that makes nothing. Its **Side** reads every name on the **Ticker**, sees the **Lines** of one rival it chooses, and may take a **Loan**.
_Avoid_: Spy office, bank, trading house

**Loan**:
An amount of one **Good** that a **Side** borrows from its **Shelf** for a deposit in **Credits**, to sell now and bring back in time. What is missing when it is due is bought at the price of that moment. A Side can have one at a time.
_Avoid_: **Debt** (that is of Credits), short sale, futures

## Land

**Claim**:
A **Side**'s right to one building on one place, in a **Match mode** that has Claims. Everything that makes, stores or studies something uses one. An **HQ**, a building with **Housing** and a **Hero**'s building don't. A Claim is in use from the **Stake** until the building is gone, and goes along when the building is sold.
_Avoid_: Plot, permit, licence

**Stake**:
The post a **Worker** sets to keep a place and a **Claim** for its **Side**. Everyone sees it, but only its **Team** knows what is meant to stand there. The Worker starts the building at once when the Side can pay. A Stake without a building expires after a while: it stays up and its Side may still build there, but any Worker may pull it out.
_Avoid_: **Claim** (when meaning the post), flag, marker

**Charter**:
What a **Side** raises at a finished **HQ** for more **Claims**. Each costs **Credits** and **Goods**, more than the one before, and there are only a few.
_Avoid_: Upgrade, HQ level

**Freight**:
The **Credits** a **Side** pays for each **Good** that enters its **Stockpile** at one of its buildings. It follows the shortest way on foot from there to the Side's **HQ** or nearest **Warehouse**, whichever is nearer, and changes when a building makes that way longer or shorter. Goods that are bought, given back or picked up by a **Hero** pay none.
_Avoid_: Transport cost, delivery fee, toll

**Warehouse**:
The building any **Faction** can have in a **Match mode** with **Claims**. It adds room to its **Side**'s **Stockpile**, and **Freight** is measured to it.
_Avoid_: Storage, depot

**Good neighbour**:
A building that touches another of the same **Side** and makes a **Good** the other uses, in a **Match mode** with this rule. Every few batches the other needs none of that Good. A building has at most two. This is not the **Neighbour** bonus of a **Faction**, though both ask for a shared edge.
_Avoid_: Feeder, supplier, adjacency bonus

**Chimney**:
What makes a building smoke, in a **Match mode** with this rule. A building that minds smoke works slower while it touches one, whichever **Side** owns either.
_Avoid_: Pollution, bad smell, dirty building

**Over the fence**:
A trade between two **Sides** whose buildings touch: one makes a **Good** the other uses, and the Good goes straight across at the **Exchange**'s price, without its fee, its **Shelf** or **Freight**. Both must agree and either can end it. Only the two Sides and a **Spectator** see it.
_Avoid_: Fence trade (in text for players), contract, direct deal

**Bigger**:
Said of a factory or **Resource Station** that was upgraded once, in a **Match mode** with this rule. It takes in and gives out twice as much. In a mode with an **Exchange** it does so with the same **Crew**; in one with **Tools** it has twice the places and needs **Power**. The building is closed while it is made Bigger, and everyone who sees it sees the scaffolding.
_Avoid_: Level 2, upgraded, large

**Cleaner**:
What a factory can be made in place of **Bigger**, in a **Match mode** with this rule. It leaves no **Waste** and needs one fuel less now and then, as fast as before and without **Power**.
_Avoid_: Eco, green, filter

**Waste**:
A **Good** that comes out of a recipe beside what it is made for: Slag, Sawdust or Manure. It fills the **Out-tray** like any other Good. **Haulers** bring it to a **Waste heap** in the circle, or to the **Depot**, which takes waste only up to a share of its room. Some recipes use it.
_Avoid_: Trash, garbage, by-product (that may be wanted)

**Waste heap**:
A cell its player marks for one kind of **Waste** at a time. It costs nothing and is there at once, but only a few may lie empty. Haulers fill it and take from it for recipes that want the waste. It can't be taken away while anything lies on it, and a heap of Sawdust that is destroyed burns what stands beside it.
_Avoid_: Dump, landfill, tip

**Long shift**:
What a **Crew** works until its player ends it: the building is faster, and each Unit owes as much rest as it overworked. It takes that rest inside a building on a normal shift, where it does nothing meanwhile, or while it is idle.
_Avoid_: Overtime, double shift, crunch

**Tools**:
A **Good** that makes a factory faster while its player gives it some. They wait in its **In-tray**, and one lasts for a number of batches.

## Units

**Unit**:
Anything mobile that a **Side** owns and gives **Orders** to. Standard Units are at most half a **Build grid** cell wide; a **Hero** may be wider.
_Avoid_: Robot (when meaning any Faction's Unit), troop

**Robot**:
A **Unit** of the **Clankers**.

**Hero**:
A unique **Unit** specific to its **Faction**, spawned from its own building. A **Side** can have only one at a time, and it does not count toward the **Unit cap** or **Housing**. Each Hero has three combat abilities and two support abilities, which are **Passive**, **Castable**, or **Active**. In a **Match mode** without combat only the support abilities work, some with a **Second meaning**.
_Avoid_: Commander, champion

**Second meaning**:
What a support ability of a **Hero** does in a **Match mode** without combat when what it does elsewhere would be nothing there. It keeps its name.
_Avoid_: Alternate ability, economy version

**On foot**:
What a **Hero** is that has left the machine it rides, such as **Boss Grizzik** after he leaps out of his walker: the same Hero and the same **Orders** in a weaker body, until the Side has given it what a new machine takes.
_Avoid_: Dismounted, pilot, second form

**Passive ability**:
A **Hero** ability that is always on without needing an **Order**.

**Castable ability**:
A **Hero** ability triggered once by an **Order** and then unavailable until its cooldown finishes.

**Active ability**:
A **Hero** ability toggled on and off by an **Order**, keeping its effect until turned off.

**Quick cast**:
A setting that has the key of a **Hero** ability cast it at the cursor, *on press* or *on release*, instead of aiming it for a click. There is one value for everything; a Hero can have its own, and so can each ability.
_Avoid_: Smart cast, instant cast

**Trap**:
What a **Hero** such as **Skitch the Taxman** lays on the ground for the first enemy **Unit** that comes near. Only its **Team** sees it until it goes off.
_Avoid_: Mine, bomb (that sticks to a **Unit**)

**Condition**:
Something done to a **Unit** for a while: a change of its move speed, attack speed, damage dealt or damage taken, or being stunned, silenced, marked or armoured. Of two of the same kind the stronger counts; different kinds combine.

**Aura**:
What an ordinary **Unit** does for certain Units of its **Team** near it, by standing there: it gives them a **Condition** for as long as they stay near. Auras of the same kind don't add up.
_Avoid_: Buff, song, field

**Stunned**:
A **Condition** in which a **Unit** can't move, attack, work or use abilities.

**Silenced**:
A **Condition** in which a **Unit** can't use abilities.

**Marked**:
A **Condition** in which a **Unit** takes more damage from the **Side** that marked it.

**Armour**:
A **Condition** that takes damage in place of the **Unit**'s HP until it is used up.

**Duel**:
A **Condition** of two **Units**, one of them **Warmother Ursha**, in which each can attack only the other. Anyone else may attack either.
_Avoid_: Taunt (that is **Taunted**), Challenge (that is the ability that starts one)

**Taunted**:
A **Condition** in which a **Unit** must attack the **Hero** who drew it, **Sir Bumble of the Wax Gate**, for as long as it can. Its own **Order** goes on afterwards.
_Avoid_: Duel (that binds two **Units** to each other), aggro

**Forced movement**:
A push, a drag or a leap: movement that isn't a **Unit**'s own walk. Its **Order** waits meanwhile.
_Avoid_: Toggle, stance

**Worker**:
A **Unit** that gathers **Raw resources**, builds at **Construction sites**, or both.
_Avoid_: Gatherer, harvester, collector

**Assign to Station**:
An order for a **Worker** to repeatedly gather a **Raw resource** and deliver it to a **Resource Station**.

**Deliver Cargo**:
A one-time order for a **Worker** to unload the **Raw resource** it is already carrying at a matching **Resource Station**, or in a **Match mode** without a **Stockpile** at any building with room for it.

**Carry**:
An **Order** for a **Worker** in a **Match mode** without a **Stockpile**: it brings **Goods** from one building to another, a handful at a time, until nothing is left to fetch or the other has all it needs. Given only where to, it fetches from the nearest building that has some. To a **Depot** it brings what lies in the fullest **Out-tray**.
_Avoid_: Haul (when meaning the Order), transport, ferry

**Combat unit**:
A **Unit** whose main job is fighting, or helping those who fight with its **Aura**, in which case it may have no weapon. One that fires **Ammo**, **Mana** or **Scrap** carries it in a **Magazine**.
_Avoid_: Soldier, battle unit

**Combat robot**:
The **Clankers**' **Combat unit**, which shoots enemy Units and buildings.

**Unit cap**:
The most **Units** a **Side** may have: a fixed number, or its **Housing** up to a maximum, as its **Faction** says. Where there are **Tiers**, the number is that of its Tier. It counts those alive plus those being built right now. Units still waiting in a **Production queue** do not count, and a **Hero** does not count.
_Avoid_: Population, supply, unit limit

**Half place**:
The room under a **Unit cap** that a small **Unit** takes: two of them fit where one other Unit does. A small Unit that **Retrains** for a larger job needs the room for it first.
_Avoid_: Population, slot, half a Unit

**Production building**:
A building that makes **Units**, such as the **Robot Factory**.

**Production queue**:
The **Units** a **Production building** has been ordered to build, waiting in order. No Goods are spent until a Unit's build starts.
_Avoid_: Build order, wish list

**Magazine**:
The limited supply of **Ammo**, **Mana**, **Scrap** or **Embers** carried by a **Combat unit** that fires it, refillable where it can **Rearm**. Some weapons take from it with each hit. A **Guard**, **Stabber** or **Spearling** has none.

**Rearm**:
The action of a **Combat unit** refilling its **Magazine** from the **Stockpile** at a friendly building that supplies its **Good**: a **Munitions Factory** for **Ammo**, a **Mana Well** for **Mana**, a **Scrap Workshop** for **Scrap**. Where there is no Stockpile it happens at any building of its **Side** with the Good in a tray, also in a **Depot**, and fills the **Pack** too.
_Avoid_: Resupply, reload (as the order or state name)

**Auto-rearm**:
A **Combat unit**'s setting to go and **Rearm** by itself when its **Magazine** runs empty, then carry on with its **Orders**. When it is off, the Unit stops and waits. In Long Combined it is on from the start, and a fighter goes for food too when it is **Hungry**.

**Pack**:
The meals a fighter carries in a **Match mode** without a **Stockpile**, besides its **Magazine**. It eats one every few minutes and fills the Pack where it **Rearms**, or beside any building of its **Side** that has the food in a tray. What it eats depends on its **Faction**; Clankers eat nothing, so their Packs hold none. In a building it eats from its Pack too, and then what is brought. Those who have no weapon have no Pack.
_Avoid_: Rations (that is a Good), backpack, supplies

**Hungry**:
Said of a fighter whose **Pack** is empty and whose last meal is over. It attacks at half speed and recovers no HP. It never dies of it.
_Avoid_: Starving

**Stick**:
What a fighter hits with whose **Magazine** is empty, in a **Match mode** with **Packs**: much weaker, and only as far as it reaches.

**Idle**:
A **Unit** with nothing to do: no **Order**, an empty **Order queue**, and not fighting, gathering, building, rearming or recovering health at an **HQ**.
_Avoid_: Inactive, unassigned

**Step aside**:
What an **Idle** **Unit**, or one waiting to **Rearm**, does when a teammate held up behind it needs the space: it walks a short way to a free place clear of the teammates' paths and stays there. It never steps aside for enemies. The Team's **Idle** Units also step aside off a building placed over them, clear of its **Construction site**.
_Avoid_: Make way, yield (as the behaviour's name)

**Reserve**:
The **Bot**'s **Combat units** held near its **HQ** to defend it while other Units attack.

**One-strike weapon**:
A melee weapon that kills the **Unit** using it as its strike lands. That Unit counts as lost, and nobody gets the credit. If the target is gone before the strike, the Unit lives.
_Avoid_: Suicide attack, kamikaze, sacrifice, self-destruct

## Humans

**Guard**:
A **Combat unit** of the **Elarans**: a **Human** who fights in melee and needs no **Ammo** or **Mana**. Their shield can block a ranged shot.
_Avoid_: Soldier, warrior, knight

**Mage**:
A **Combat unit** of the **Elarans**: a **Human** who fights at range with **Mana** from a **Magazine**.
_Avoid_: Wizard, marksman

**Retrain**:
An **Order** for a **Human**, **Goblin**, **Orc**, **Kobold**, **Crow** or **Bee** to go to a building that trains them, such as a **Barracks**, **Fight Pit**, **Fighting Ring**, **Drill Cave**, **Boarding School** or **Royal Yard**, and change job: a **Worker** becomes a **Combat unit**, one of those becomes a Worker again, or an Orc becomes an **Elite** at a **Moot Stone**. They stay the same **Unit** throughout.
_Avoid_: Produce, upgrade, convert

## Goblins

**Stabber**:
A **Combat unit** of the **Snaggletooths**: a small **Goblin** who fights in melee and takes only a **Half place**.
_Avoid_: Shiv, rogue, assassin

**Boomer**:
A **Combat unit** of the **Snaggletooths**: a **Goblin** who fires rockets that burst where they land, some of them off their mark. The rockets are **Scrap** from a **Magazine**.
_Avoid_: Rocketeer, bomber, artillery

## Orcs

**Cleaver**:
A **Combat unit** of the **Gorrakai**: an **Orc** who fights in melee and strikes faster the more they are hurt.
_Avoid_: Berserker, warrior, axeman

**Drummer**:
A **Combat unit** of the **Gorrakai**: an **Orc** without a weapon, whose **Aura** makes the Orcs near them stronger and faster.
_Avoid_: Bard, musician, support, healer

**Elite**:
A **Cleaver** or **Drummer** who has **Retrained** at a **Moot Stone** for **Glory**, and is a stronger one of the same kind: an _Elite Cleaver_ or _Elite Drummer_.
_Avoid_: Veteran, champion, level, upgrade

## Kobolds

**Spearling**:
A **Combat unit** of the **Cinderhoard**: a **Kobold** who fights in melee, cheap and weaker than most.
_Avoid_: Spearman, pikeman, lancer

**Ember Priest**:
A **Combat unit** of the **Cinderhoard**: a **Kobold** who throws fire from range, using **Embers** from a **Magazine**.
_Avoid_: Mage (that is the Elarans' fighter), shaman, pyromancer, priest (alone)

## Crows

**Pilferer**:
A **Crow** who **Steals**: fast, and weak in a fight. Enemies fire at one as at a **Combat unit**.
_Avoid_: Thief (as the Unit's name), rogue, scout

**Hookblade**:
A **Combat unit** of the **Blackquill**: a **Crow** who fights in melee and takes a shot out of the target's **Magazine** with each hit.
_Avoid_: Swordsman, pirate, rogue

## Bees

**Stinger**:
A **Combat unit** of the **Combhold**: a **Bee** whose one strike is very strong and kills it.
_Avoid_: Bomber, suicide unit, kamikaze

**Drone Guard**:
A **Combat unit** of the **Combhold**: a **Bee** who fights in melee and has a **Home ground**.
_Avoid_: Guard (that is the Elarans' fighter), drone (alone), Royal Guard

**Home ground**:
The ground near the finished buildings of a **Unit**'s own **Side**, where a Unit with this rule deals more damage and takes less.
_Avoid_: Home turf, territory, defender's bonus, aura

## Commands

**Order**:
An instruction a player or **Bot** gives its own **Units** or buildings, such as a move, **Attack-move**, **Assign to Station** or **Demolish**. Orders are what a **Replay** records.
_Avoid_: Command (when meaning one instruction)

**Attack-move**:
An **Order** to move to a point and fight the enemy **Units** and buildings met on the way, then carry on to the point. A **Combat unit** without a weapon goes along behind the fighters it helps.
_Avoid_: A-move, attack-ground

**Charge**:
A **Combat unit** going, without an **Order**, for an enemy past its weapon range but within its engage range, as **Guards**, **Stabbers**, **Cleavers**, **Spearlings**, **Hookblades**, **Stingers** and **Drone Guards** do. An **Idle** Unit charges only as far as its leash and then walks back to where it stood.
_Avoid_: Chase, aggro, rush

**Order queue**:
The **Orders** a **Unit** has been given to carry out one after another once its current Order is done.
_Avoid_: Waypoints, command queue

**Command group**:
A player's saved set of their own **Units**, recalled with one key.
_Avoid_: Control group, squad, hotkey group

**Combat mode**, **Building mode**:
The two modes of a player's number keys: they select **Command groups** in one and pick from the build bar in the other. Only the player's own controls know them, and everything else is the same in both.
_Avoid_: Build menu, command mode

## Buildings

**HQ**:
The starting building and storage for a side, where idle friendly **Units** can recover health nearby. A **Side** may build one more HQ; a Side with no HQ left is **Defeated**.
_Avoid_: Base, headquarters, main base

**Tier**:
How far a **Side**'s main **HQ** has grown, in a **Match mode** that has Tiers: Outpost, Settlement, Town and Capital, or a **Faction**'s own names, such as Version 1.0 to 4.0. It sets the **Unit cap** and what the Side may build and make. The next one costs a **Bill** and may have needs. Then the HQ is closed for a while, and every Side hears it. A Tier is only lost with the main HQ: another HQ then takes over one Tier lower.
_Avoid_: Level, age, era, tech level

**Resource Station**:
A building where **Workers** deliver a single **Raw resource** from nearby **Deposits** into the **Stockpile**. Each takes one kind and is named after it, such as the **Wood Station**. A **Faction** may have its own for **Wood**, **Ore** and **Crystal**; those for the other Raw resources are the same for all. A **Match mode** may offer these to every **Side**, each only where the **Map** has **Deposits** for it.

**Tired land**:
The state of a Farm's field after many harvests without a rest. It then gives half as much until it has rested. A field rests whenever the Farm runs no cycle: paused, without a crew or without its **Goods**.
_Avoid_: Exhausted, depleted (that is a **Deposit** without **Yield**), spent, fertility

**Gathering around a Deposit**:
How a **Resource Station** with this rule gets a **Good** that no **Deposit** holds: **Workers** collect it around any Deposit of a **Raw resource** near the Station. The Deposit loses nothing, and several Stations can use the same one, but while it is empty nobody gathers there, whether or not it will grow back.
_Avoid_: Infinite Deposit, free resource, farming, tapping

**Neighbour**:
A finished building that shares at least one cell edge with another of the same **Side**. Touching at a corner doesn't count, nor does an ally's building, a **Construction site** or one being **Deconstructed**. In a **Faction** with this rule each Neighbour makes a building that works or shoots faster, and any other take less damage, up to a most that count.
_Avoid_: Adjacent building, cluster, connected building, aura

**Fit**:
Said of two kinds of building that give each other more as **Neighbours** than others do. Which kinds Fit is part of the **Faction**, and it always holds both ways.
_Avoid_: Match, combo, synergy, pair bonus

**Construction site**:
A placed, unfinished building that **Workers** can be ordered to build. It can take damage and begins operating when construction finishes. It may be placed over its **Team**'s **Idle** **Units**, which **step aside** off it; Workers make no progress while any Unit stands on it.

**Deconstruct**:
To take apart one's own building or **Construction site** over time, getting back part of its cost when it is gone. A Construction site with no progress yet is removed at once with its full cost back.
_Avoid_: Sell, recycle, salvage

**Demolish**:
To destroy one's own building or **Construction site** at once, getting nothing back. An **HQ** cannot be Demolished.
_Avoid_: Self-destruct, scuttle

**Crank**:
An **Order** that makes a building work faster until its player turns it off. While Cranked it doesn't heal and steadily loses HP. A building that reaches 0 HP while Cranked explodes, which hurts everything close to it, its own **Side**'s too. **Boss Grizzik**'s Kick It has buildings work as if Cranked without losing HP.
_Avoid_: Overclock (that is a **Hero** ability on **Units**), overdrive, boost

**Recipe**:
What a factory takes and makes in one cycle. A building can know several, of which one is active. Some belong only to certain **Match modes**, and a building with none in the match's mode isn't in it. **Switching** to another loses the batch in the machine and keeps the building standing still for a while, which everyone who sees it can tell.
_Avoid_: Formula, blueprint, production mode

**Metal Factory**:
The building that refines **Ore** into **Metal** using **Wood** as fuel.

**Robot Factory**:
The building that manufactures **Robots** from **Metal** and **Crystal**.

**Munitions Factory**:
The building that manufactures **Ammo** from **Metal**.

**Turret**:
A stationary defense building that consumes **Ammo** to fire.

**The Switch Room**:
The **Clankers** building that spawns, revives, and shelters **Foreman-01**.

**The Blast Dock**:
The **Clankers** building that spawns, revives, and shelters **Bulwark**.

**House**:
An **Elaran** building that provides **Housing** and that new **Workers** arrive at.
_Avoid_: Home, hut

**Housing**:
The room for **Units** in a **Side**'s **HQs** and **Houses** or **Hovels**, which sets how many it may have. The **Faction**'s maximum also limits it, and so the arrivals: Housing beyond that maximum brings nobody more. While there is room, new **Workers** arrive over time for free. Losing Housing harms nobody, but nobody arrives until there is room again.
_Avoid_: Shelter (that is protection from hazards), population, supply

**Paid arrival**:
An arrival of a new **Unit** that its building brings sooner by taking some of a **Good**: once per countdown, it cuts the time left. The building pays by itself whenever its **Side** can, until its player turns that off.
_Avoid_: Bribe, rush, boost, buying Units

**Barracks**:
The **Elaran** building where **Humans** **Retrain**.

**Smelter**:
The **Elaran** building that refines **Ore** into **Metal** using **Wood** as fuel.

**Mana Well**:
The **Elaran** building that makes **Mana** from **Crystal**, and where **Mages** **Rearm**.

**Arcane Tower**:
The **Elaran** stationary defense building, which consumes **Mana** to fire.
_Avoid_: Turret (that is the Clankers' building), mage tower

**Meal**:
What one person eats every few minutes in Long Combined: a Bread, a Rations or a Paste, or two pieces of raw food. **Workers** walk to it at the nearest **HQ**, **Depot** or **Granary**; a fighter has it in its **Pack**. Who went without for a minute is **hungry** and works at half speed until the next one, and with no Meal in store nobody new arrives. Nobody dies of it. Clankers eat none.
_Avoid_: Upkeep (that is what a Side with a Market uses up), ration (when meaning a Meal of any kind)

**Granary**:
A store for food and nothing else in Long Combined. People eat there, fighters fill their **Packs** there, and **Haulers** bring it the food its **Depot** has too much of.
_Avoid_: Warehouse (that makes room in a Stockpile), larder, silo

**Home upgrade**:
What a **House** or another home can be made once, from the second **Tier** on: an **Upper floor**, which gives more **Housing**, or a **Stove**, which keeps its people warm in a Storm. Its **Bill** is hauled to it, and people live on in it meanwhile.
_Avoid_: Renovation, extension

**Comfort**:
A **Good** that makes life nicer without anybody needing it, in Long Combined: Bread, Clothes, Brandy, Fizz, Jewels or Honey. People use it up from the shelf of a **Commons** near their homes. How many different ones they expect follows from their **Tier**. A **luxury** is a Comfort that counts half when it stays the only luxury.
_Avoid_: Amenity, entertainment, happiness Good

**Habit**:
A **Comfort** people have had for two whole **Weather cycles** in a row. From then on it costs a step of **Morale** whenever it is missing, until people leave in a **Walkout** and take one missing Habit along.
_Avoid_: Addiction, need

**Need**:
What the **Units** of a **Faction** can't do without in Long Combined: **Meals** and beds for living people; charge, a dry place and **Maintenance Kits** for Robots. A Need that is missing costs **Morale**, and a **Tier** may ask for it.
_Avoid_: Demand (that is what a Market has), want, requirement

**Maintenance Kit**:
A **Good** that is used up on a Robot at a **Charging Station**, from **Settlement** on. One lasts about a **Weather cycle**. A Robot without one makes its **Side** Worn.
_Avoid_: Repair kit, spare parts, Upkeep


**Morale**:
How the people of a **Side** feel, as one of four steps. Those of living people are Proud, Steady, Grumbling and **Walkout**; a **Faction** may have its own names, causes and effects. The game shows the word of the step and what moves it, never a number. "Mood" means the same in code and running text.
_Avoid_: Happiness, loyalty, satisfaction

**Walkout**:
The lowest step of **Morale**, after a whole cycle with too much missing. One in five, but never the last Worker, leaves work, stands at the **HQ**, takes no **Orders** and names one **Good**: the **wish**. If it is brought in time they go back to work. If not they leave the match, and may arrive at a rival whose people are at their best step.
_Avoid_: Strike (that is what a **Storm** does to a building), riot, desertion

**Seized**:
The lowest step of **Morale** of the **Clankers**, below Tuned, Fair and Worn. One in five Robots stops where it is, also on a road, and takes no **Orders**. They go on by themselves once their **Side** is off that step.
_Avoid_: **Flat** (that is an empty **Battery**), broken, on strike

**Hurt**:
What a **Unit** of Long Combined is that a **Storm** caught outside or that lost most of its HP in a fight: it walks slowly and does no work until it has rested. It rests in a bed at home, in the **HQ**, or sooner in an **Infirmary** or a **Service Bay**. It keeps no place in a crew meanwhile. **Heroes** are never hurt.
_Avoid_: Wounded, injured, sick, damaged (that is only a loss of HP)

**Infirmary**:
A building with beds where the **Hurt** are well in half the time while somebody works there, and at once with a Medicine. Its player says whether fighters or **Workers** get that first.
_Avoid_: Hospital, clinic, healing station

**Service Bay**:
What an **Infirmary** is for Robots: it runs on **Power**, and what puts them on their feet is Metal.
_Avoid_: Repair shop, garage, Charging Station (that fills batteries)

**Commons**:
A building of Long Combined with a shelf for up to five kinds of **Comfort**, for everybody who lives near it. Every rival who sees it can read the shelf, unless its door is locked.
_Avoid_: Tavern, pub, market

**Watchtower**:
A tower of Long Combined with a place for one. While somebody is in it, it sees far and onto **High ground** of the next level, and warns its **Team** when enemy fighters come into sight. A lit lamp lets it see through what hides the land, and everybody sees the tower.
_Avoid_: Lookout, scout tower, Crow's Nest (that is the **Blackquill**'s building)

**Road Gate**:
A beam over a road with a hut beside it. While somebody is in it, it stops the enemies of its **Team** and nobody else, until it is broken or its player leaves it open. **Carts** of its own **Side** slow down for it.
_Avoid_: Barrier, checkpoint, toll gate, wall

**Hovel**:
A **Snaggletooth** building that provides **Housing** and that new **Workers** arrive at.
_Avoid_: House (that is the Elarans' building), hut, shack

**Fight Pit**:
The **Snaggletooth** building where **Goblins** **Retrain**.
_Avoid_: Barracks (that is the Elarans' building), arena

**Scrap Workshop**:
The **Snaggletooth** building that makes **Scrap** from **Wood** and **Ore**, takes in Scrap that **Workers** carry off, and where **Boomers** **Rearm**.
_Avoid_: Scrapyard, junkyard

**Rocket Post**:
The **Snaggletooth** stationary defense building, whose rockets use up **Scrap** and burst where they land.
_Avoid_: Turret (that is the Clankers' building), rocket tower

**Hide Tent**:
A **Gorrakai** building that provides **Housing** and that new **Workers** arrive at.
_Avoid_: House, Hovel (those are other Factions' buildings), yurt

**Fighting Ring**:
The **Gorrakai** building where **Workers** **Retrain** into **Cleavers** and **Drummers** for free, and any of these back into Workers.
_Avoid_: Barracks, Fight Pit (those are other Factions' buildings), arena

**Forge**:
The **Gorrakai** building that makes **Metal** from **Wood** and **Ore**.
_Avoid_: Smelter (that is the Elarans' building), smithy

**Moot Stone**:
The **Gorrakai** building where a **Side** swears **Oaths** and **Elites** are made. A Side has one at most.
_Avoid_: Altar, shrine, totem, oath stone

**Boulder Tower**:
The **Gorrakai** stationary defense building, which throws **Ore**.
_Avoid_: Turret (that is the Clankers' building), catapult

**Warren Hole**:
A **Cinderhoard** building that provides **Housing** and that new **Workers** arrive at.
_Avoid_: House, Hovel, Hide Tent (those are other Factions' buildings), burrow

**Drill Cave**:
The **Cinderhoard** building where **Kobolds** **Retrain**.
_Avoid_: Barracks, Fight Pit (those are other Factions' buildings), mine

**Melting Pit**:
The **Cinderhoard** building that makes **Metal** from **Wood** and **Ore**.
_Avoid_: Smelter, Forge (those are other Factions' buildings), cauldron

**Ember Shrine**:
The **Cinderhoard** building that makes **Embers** from **Wood** and **Crystal**, and where **Ember Priests** **Rearm**.
_Avoid_: Altar, temple, Mana Well (that is the Elarans' building)

**Ember Spitter**:
The **Cinderhoard** stationary defense building, which consumes **Embers** to fire.
_Avoid_: Turret (that is the Clankers' building), flame tower, dragon head

**Crow's Nest**:
A **Blackquill** building that provides **Housing**, that new **Workers** arrive at and that sees far.
_Avoid_: House, Hovel, Hide Tent (those are other Factions' buildings), watchtower

**Boarding School**:
The **Blackquill** building where **Workers** **Retrain** into **Pilferers** and **Hookblades**, and either back into Workers.
_Avoid_: Barracks, Fight Pit, Fighting Ring (those are other Factions' buildings), academy

**Smithy**:
The **Blackquill** building that makes **Metal** from **Wood** and **Ore**.
_Avoid_: Forge, Smelter (those are other Factions' buildings)

**Fence's Stall**:
The **Blackquill** building that takes **Stolen Goods** in, as an **HQ** does, and whose **Crew** trades **Crystal** for **Shinies**.
_Avoid_: Market, shop, black market

**Hook Tower**:
The **Blackquill** stationary defense building, which throws **Metal** hooks.
_Avoid_: Turret (that is the Clankers' building), harpoon tower

**Honey Press**:
The **Combhold** **Resource Station** for **Honey**. It can stand by any **Deposit**.
_Avoid_: Honey Station, apiary, farm

**Hex Hive**:
A **Combhold** building that provides **Housing** and that new **Workers** arrive at.
_Avoid_: House, Hovel (those are other Factions' buildings), comb, cell

**Royal Yard**:
The **Combhold** building where **Bees** **Retrain**.
_Avoid_: Barracks (that is the Elarans' building), Queen's Court, court

**Wax Smelter**:
The **Combhold** building that makes **Metal** from **Wood** and **Ore**.
_Avoid_: Smelter (alone, that is the Elarans' building), forge

**Sting Post**:
The **Combhold** stationary defense building, which consumes **Honey** to fire.
_Avoid_: Turret (that is the Clankers' building), stinger tower

**The Walker Shed**:
The **Snaggletooth** building that spawns, revives, and shelters **Boss Grizzik**, and where he gets a new walker for **Scrap** from the **Stockpile**.

**The Bang Hut**:
The **Snaggletooth** building that spawns, revives, and shelters **Auntie Fizz**.

**The Tusk Hall**:
The **Gorrakai** building that spawns, revives, and shelters **Warmother Ursha**.

**Shared production building**:
A factory that belongs to no **Faction**, such as the Sawmill or the Core Foundry: the **Match mode** lists those it has, every Faction may then place the same ones, and its own **Workers** crew them. A Faction whose Workers crew nothing, like the **Clankers**, runs them at full speed. One that nobody can have the inputs for on the **Map** isn't offered.
_Avoid_: Common building, neutral factory

**The Great Drum**:
The **Gorrakai** building that spawns, revives, and shelters **Skarn One-Drum**.

**The Volcano Nest**:
The **Cinderhoard** building that spawns, revives, and shelters **Vexarra, the Waking Dream**.

**The Tax Vault**:
The **Cinderhoard** building that spawns, revives, and shelters **Skitch the Taxman**.

**The Wrecked Prow**:
The **Blackquill** building that spawns, revives, and shelters **Captain Jackdaw Finch**.

**The Back Room**:
The **Blackquill** building that spawns, revives, and shelters **Madam Corvina**.

**The Queen Cell**:
The **Combhold** building that spawns, revives, and shelters **Queen Amberlyn IV**.

**The Wax Gate**:
The **Combhold** building that spawns, revives, and shelters **Sir Bumble of the Wax Gate**.

**The Captain's Quarters**:
The **Elaran** building that spawns, revives, and shelters **Captain Maren Vale**.

**The Mana Spire**:
The **Elaran** building that spawns, revives, and shelters **Archmage Ysolde Tarn**.

**Crew**:
The **Humans**, **Goblins**, **Orcs**, **Kobolds**, **Crows** or **Bees** working inside a building, and the **Order** that sends them in. The more there are, the faster it works. A **Smelter**, **Mana Well**, **Scrap Workshop**, **Forge**, **Melting Pit**, **Ember Shrine**, **Smithy**, **Fence's Stall** or **Wax Smelter** stops without one; an **Arcane Tower** fires without one, and faster with a **Mage** inside.
_Avoid_: Garrison, staff, operator

**Power**:
What machines and **Turrets** use in a **Match mode** that has it. It is made in **Generators**, carried by **Pylons** and used the moment it is made. It is no **Good**: nobody carries it, and what isn't used is lost unless an **Accumulator** stores it. A **Clanker** building without it stands still; for a **Crew** it stands in for half of the people.
_Avoid_: Electricity, energy

**Generator**:
A building that burns fuel from its **In-tray** and makes **Power** while its fire burns, whether anybody uses it or not. Its smoke shows through the **Fog of war**, roughly where it is.

**Cold start**:
What a **Generator** needs after its fire went out: two **Workers** who turn its wheel for a while. A new one lights by itself with its first fuel.

**Battery**:
What a **Clanker Unit** works on in a **Match mode** with batteries. It empties with work, twice as fast with a load, and more slowly at rest. With a fifth left the Unit goes to charge by itself and comes back to its job, unless its **Auto-charge** is off or it was told to *Go on*: then it finishes its job whatever is left.
_Avoid_: fuel, energy, charge (that is what is in it)

**Charging Station**:
A **Clanker** building with two pads where **Batteries** are filled with **Power**. Others wait beside it, off the road. The Clanker **HQ** has two slower pads of its own. Its **charge reach** is how far away a Unit can turn low and still get there.
_Avoid_: charger, dock

**Flat**:
A **Unit** whose **Battery** is empty. It stands where it stopped and everybody sees it. Another gives it a little charge, anybody pushes it off the road, and two enemies carry it home for **Goods**. On a road it blocks **Carts** until it was pushed aside.
_Avoid_: dead, disabled, empty

**Pylon**:
Carries **Power** to the next Pylon and feeds the buildings near it. The **Clanker HQ** does the same work.

**Island**:
The **Pylons** of one **Side** that hang together, with all they feed. Each Island lives from what it makes and stores itself.
_Avoid_: Grid, subnet

**Circuit**:
Which of three a building gets its **Power** by: Vital, then Work, then Rest. What is short goes to the first ones.

**Brownout**:
Too little **Power** for a **Circuit**, so that everything on it slows down alike.
_Avoid_: Blackout (that is no power at all: the building is dark)

**Accumulator**:
Stores **Power** when there is too much and gives it back when there is too little. The fuller it is, the harder it goes up when it is destroyed.

**Evacuate**:
What the **Units** inside a building do when it is close to destruction, or is about to be **Deconstructed** or **Demolished**: they all come out next to it. Nobody can go in again until it has recovered.

## Map

**Map**:
The terrain a match is played on, with its HQs and Clusters. Each match gets a newly generated Map, shaped by the **Match settings** and its **Map seed**.
_Avoid_: Arena, level

**Map seed**:
The number that, together with the **Match settings**, decides exactly which **Map** is generated. The same seed and settings always give the same Map.

**Event seed**:
The number that decides what **Neutral** things and events do in one match. It is drawn afresh when the match starts, apart from the **Map seed**, and kept in the **Replay**, so a known **Map** gives nothing of it away. No player sees it during the match, everyone when it is over. A Host may type one in to have the same **Map events**, and the same things in the **Glades**, again. It counts for the next match only.

**Map event**:
Something that happens at a place of the **Map** and that every **Side** may answer, such as The Long Barge. It has a **Rumour**, a **Call** and a **Close**. One is on at a time, and none comes twice in a match. In Long Combined one that nobody answered may come again, and one that goes on for long stands beside the next.
_Avoid_: Quest, objective, mission, random event

**Rumour**:
The first news of a **Map event**: what comes and where, but not the details. Everyone reads it except the **Team** that did best at the last one.
_Avoid_: Forecast (that is of the **Weather** and of shocks), hint. A **Planted Rumour** is a **Scheme**.

**Call**:
The moment a **Map event** begins. Everyone hears it and reads what is wanted, what it brings, and what happens if nobody comes.
_Avoid_: Start, spawn. A **Final Call** is something else.

**Close**:
The moment a **Map event** ends, because its time is up or nothing about it can change any more. Everyone reads who did what, and it pays.
_Avoid_: Expiry, timeout

**Event ground**:
A paved place that the **Map** keeps free for **Map events**, as far for one **Side** as for the others. Everyone sees them from the start, and nobody can build there.
_Avoid_: Arena, objective point, capture point

**Deck**:
The **Map events** that can come in a match. Everyone can read it, before the match and during it, but not in which order they come.
_Avoid_: Event list, pool

**Contest**:
What a **Map event** asks of the **Sides** and how it is decided: deliver, hold least, be there first, bid, choose in secret, keep quiet, lead animals, carry out, or give a share; in Long Combined also escort or rob, hold a keep, be the last **Hero** standing, keep a promise, or help a rival. Partners are ranked together.
_Avoid_: Minigame, challenge, task

**Renown**:
What a **Side** is known for in Long Combined. **Map events** give it for helping, winning and keeping a promise, and take it for robbing and breaking one. The **Flag** of a **People** is worth some for as long as it flies. It can be below zero. To have the most is a **Breakthrough**, and whoever has enough of it, and more than everyone else, for a whole **Weather cycle** wins the match.
_Avoid_: Reputation, fame, score, honour

**White stones**:
A ring of stones around some **Event grounds** in Long Combined. Among them no **Unit** can attack or be attacked, except one that attacked elsewhere a moment ago, which isn't protected. They stay for a while after the **Close**. The white stones at the edge of a **Glade** are something else.
_Avoid_: Safe zone, sanctuary, truce circle

**People**:
Neutrals with a settlement of their own on the **Map** in Long Combined, such as The Dry Ferry. Up to three live there, and everyone sees where from the start. Each wants something of a **Side** in every **Weather cycle** and gives something to the Side with its **Flag**. Anybody can attack it, but every People hears of that. In a **Colony** "people" with a small p are its **Workers**.
_Avoid_: Tribe, natives, faction, minor civilization

**Liking**:
What a **People** thinks of one **Side**, from 0 to 5. It goes up by one after a **Weather cycle** in which the Side did all they wanted, and falls to 0 with a grudge. An answer in a **Glade** that the People watches moves it by one as well. Everyone reads it, and why it changed.
_Avoid_: Reputation, relations, friendship points

**Flag**:
The sign of a **Side** at the settlement of the **People** that likes it best, from a **Liking** of 3 on. It is worth **Renown** and that People's gift for as long as it flies.
_Avoid_: Alliance, capture, ownership

**Envoy**:
A **Worker** who took a gift of Goods to a **People** and stays there as its guest. It speaks well of its **Side**, which counts as one more **Liking** when the People chooses its **Flag**, and can ask for a **Favour**. A People has one Envoy at a time, and a richer gift from another Side sends it home.
_Avoid_: Ambassador, diplomat, spy

**Favour**:
What an **Envoy** may ask of its hosts, once in a **Weather cycle**: a roof in the **Storm**, a guide who shows the land around all settlements, or a gate that stays shut for one rival.
_Avoid_: Ability, perk, quest reward

**Story**:
Three **Map events** of one match that tell one tale, such as The Egg. What was done at one decides which comes next, two or three others later, and its card repeats who did what. A Story goes on when the **Side** that began it is **Defeated** or leaves. The ideas pages call it a chain.
_Avoid_: Quest line, campaign

**Clue**:
What a **Worker** learns in a minute about whether the Heir is real. Only its own **Side** hears it. One of the three clues of a match is wrong.
_Avoid_: Hint, evidence, quest item

**Title**:
What the Heir gives to whoever supported them, or sells in their shop. The people of that **Side** are proud of it for a **Weather cycle**.
_Avoid_: Rank, medal

**Plot**:
A small square of land beside an **HQ** that its **Side** sold to the Company from Elsewhere. Nobody builds on it but the Company, until it is bought back or the Company has left.
_Avoid_: Claim, parcel, district

**Promise of help**:
A yes to a **Map event** that asks for help, or to a **Side** that pays for it. Everybody hears it. Whoever gives no help until the **Close** loses **Renown**.
_Avoid_: Pledge, pact, alliance

**Surveyor's stake**:
What the Surveyor plants at a **Map event**. The **Side** whose **Worker** was there and stays gets **Claims** for it. A plain **Stake** is one a **Side** plants on ground of its own.
_Avoid_: Flag, marker

**Medal**:
What the Exhibition gives: for the rest of the match, what its owner makes of one **Good** sells for more. It ends when the **Side** is bought.
_Avoid_: Buff, trophy

**Closed Ramp**:
A **Ramp** to **High ground** without an HQ that nobody can use until Half a Bridge is finished. Another way up is always open.
_Avoid_: Gate, door, bridge (that is only the name of the event)

**Toll**:
What every finished building above an opened **Closed Ramp** pays at each settlement, to those who gave for it in proportion. A **Toll Gate** is a **Scheme** and something else.
_Avoid_: Tax, rent

**Glade**:
A hidden place on the **Map** that asks a question. A **Cover** stands around it, and inside is something with two to four **Choices**, of which a **Side** gets one. The **Map** places them so that every Side has as many as the others at about the same distance. It is **Quiet**, **Perilous** or **Forbidden**.
_Avoid_: Clearing, dungeon, treasure, chest

**Cover**:
The closed ring of a **Glade**, such as a Thicket or a Rockfall. No sight and no way goes through it until a **Worker** has cut a lane, and then both do, for everybody. Two kinds differ: people walk over a Salt crust as they like, though no road can lie on it, and an Old wall has one gate that a Worker opens and anybody can shut again. A **Storm** freezes Blue ice shut and blows a Dune shut, except in lanes that were melted with Coal or shored up with Planks. It isn't an **Obstacle**, which stays for the whole match.
_Avoid_: Wall, fence, hedge

**Sign**:
What the edge of a **Glade** tells about its inside. White stones say how dangerous it is, to everyone who has been there. A second one, such as smoke, hints at what is inside, to a **Side** whose Worker listened at the edge for a while. A Sign never lies.
_Avoid_: Clue, hint, omen

**Camp**:
A tent that a **Side** pitches inside an open **Glade** in **Long Combined**. Its crew works for one **Choice** there, with the Goods that were hauled to it. When its bar is full the Side has answered, and the crew comes out.
_Avoid_: Base, outpost, tent

**Centre**:
What a **Glade** is about, such as the Warm Stove or Roll Call. No Centre comes twice in a match, except that **Sides** have the same ones near their HQs. Many Glades have more than their Centre: something on the ground, a small extra for whoever answers, and often a **Twist**.
_Avoid_: Content, theme

**Twist**:
One changed rule of a **Glade**, such as a Cover that closes again or a second, smaller danger that moved in. The card names it to whoever knows what is inside. At the edge a **Sign** only tells that something is different.
_Avoid_: Modifier, mutator, affix

**Choice**:
One of the answers to a **Glade**: what it costs in people, time and Goods, and what it gives. The first bar that fills wins it, and then the other Choices are gone. Two **Sides** can share one, for half the price and half of what it gives. Some are only for one **Faction**: rivals see that its people do something there, and not what.
_Avoid_: Option, reward

**Survey party**:
The one Worker with a loaded cart that a **Side** sends to a called **Glade** in **Short Economy**. It can't be attacked. The first to arrive opens the Glade, and they choose in the order they came, with what is on the cart.
_Avoid_: Expedition, scout

**Clock**:
How long an open **Perilous** **Glade** waits for an answer, and what happens then. The card says both from the start. It is about whoever lives nearest, no matter who opened the Glade.
_Avoid_: Timer, countdown, trap

**Creature**:
A **Neutral** **Unit** that belongs to a **Glade**, such as the Lamp Mother. It does one thing at a time, which its tooltip tells in two sentences, and walks, is seen and is hit like any other Unit.
_Avoid_: Monster, boss, mob

**Burden**:
One large thing out of a **Glade** that a single **Unit** carries home slowly, such as an egg or an engine. It is no **Good** until it is home. When its carrier falls or is sent elsewhere it lies there, and anybody may pick it up.
_Avoid_: Loot, treasure, item

**Forbidden Glade**:
A **Glade** with three white stones. There are one or two in a match, always between **Sides**. Everybody hears when one is opened, and what is inside.
_Avoid_: Legendary Glade, boss room

**Relic**:
One of a kind among the things that a **Unit** carries out of a **Glade**, such as the Honest Bell. In a building of a **Side** it changes a rule for that Side, and has a price that everybody knows. Of several, only the one put down last works. In **Long Combined** a rival's Worker can take it out of the building, or wrap up one that rings so that it keeps quiet, and it lies where its carrier fell, for anybody. In **Short Economy** nobody can steal it, but its owner can sell it.
_Avoid_: Artifact, legendary item

**Ruin**:
A building that a **Glade** leaves to the **Side** that answered it, such as the Nail or the Deep Cellar. It stays where it is, needs neither crew nor power, and can't be built again. What it does mostly holds for everybody near it, rivals as well.
_Avoid_: Wonder, monument, landmark

**Kept guardian**:
A creature of a **Glade** that a **Side** led home instead of fighting it. It holds one building of that Side at a time, eats Goods or takes power there, and takes no **Order** but to go to another. One that goes hungry too long turns on whatever is nearest.
_Avoid_: Pet, summon, tame creature

**Thorn Hedge**:
A wall that only a **Side** can build that gave the Green Heart a garden. Nobody walks through it, and it hurts whoever strikes it from close by.
_Avoid_: Living wall, thicket wall

**Harm**:
What one **Side** took from another or destroyed, as the Empty Court remembers it: Goods stolen, what a destroyed building was made of, or what a Scheme cost. The court can make a Side pay it back.
_Avoid_: Crime, offence

**Elevation level**:
One of the flat heights the ground of a **Map** sits at. Neighbouring levels are separated by **Cliffs** and joined by **Ramps**.
_Avoid_: Terrace, tier, layer

**Cliff**:
An impassable drop between two **Elevation levels**.

**Ramp**:
A walkable slope joining two **Elevation levels**. Units can only move between levels by a Ramp.
_Avoid_: Slope (when meaning the passage)

**High ground**:
Ground on a higher **Elevation level** than the observer. Units and buildings cannot see onto High ground across a **Cliff**, and their shots up a Cliff can miss.

**Obstacle**:
An impassable feature on the ground of a **Map**, such as a rock or ridge, apart from **Cliffs**.
_Avoid_: Blocker, doodad

**Build grid**:
The square grid on the **Map** that buildings, **Deposits**, and roads snap to. Buildings may stand flush; a one-cell gap between them is a passage for **Units**.
_Avoid_: Placement grid, tile grid

**Road**:
Cells of the **Build grid** that are laid for traffic: a **Dirt road**, a **Paved road** or **Rail-bed**. Only some **Match modes** have them. A Road belongs to the ground and not to a **Side**: anyone may use it and anyone's **Workers** may tear it up.
_Avoid_: Path (that is the way a **Unit** takes), street, track

**Dirt road**:
The **Road** that costs only the digging, except for a **Faction** that pays for every Road. Everyone walks a little faster on it.
_Avoid_: Trail, path

**Paved road**:
A **Road** of Stone or Bricks. Everyone walks faster on it than on a **Dirt road**.
_Avoid_: Highway, stone road

**Rail-bed**:
The **Road** for Carts alone. Nobody can walk across it or build on it, so it needs **Crossings**, and it may not cut off the last way to a building or a **Deposit**.
_Avoid_: Railway, rails, track

**Crossing**:
A cell where three or four **Roads** meet, or where a **Dirt road** or a **Paved road** leads straight over **Rail-bed**. One **Cart** at a time goes over it. Over Rail-bed it is also the only place to walk across. A right-of-way sign lets the Carts of one direction go first.
_Avoid_: Junction, intersection, level crossing

**Cart**:
What carries twenty **Goods** at once between **Depots**, on **Roads** only. A **Worker** has to pull it. It isn't a **Unit**: it takes no **Orders** and drives for its **Line**. Without one it waits in a yard. A broken Cart is mended with Goods from a **Cart Yard**.
_Avoid_: Wagon, truck, vehicle

**Line**:
A standing instruction: this **Good** goes from this **HQ** or **Depot** to that one, on this many **Carts**, and perhaps another Good on the way back. It says nothing about which **Roads** they take.
_Avoid_: Route (that is the way one Cart takes), trade route, connection

**Keep**:
How much of a **Good** a **Depot** holds back from its **Lines**. Haulers and builders may still take it.
_Avoid_: Reserve (a Bot's fighters), minimum, limit

**Cart Yard**:
The building that makes **Carts** and has the Goods to mend broken ones.

**Flow view**:
What the player sees while holding one key: the buildings grey, the **Lines** with what they delivered, the Goods on the **Carts** as coloured dots, and each **Crossing** coloured by how long Carts wait there.
_Avoid_: Overlay, logistics mode

**Minimap**:
A top-down view of the map that shares the player's **Fog of war** and shows the area covered by the gameplay camera. It is turned so that its top is roughly the player's **Start heading**, and it stays that way for the whole match. A **Spectator**'s Minimap is not turned.

**Start heading**:
The direction a player's camera faces at the start of a match: from their own HQ toward the centre of the **Map**. The player can turn the camera freely and return to the Start heading at any time.
_Avoid_: Default rotation, north

**Fog of war**:
A player's view of the map, based on their **Team**'s **Current sight** and **Exploration**. Dimmed areas show explored terrain and discovered **Deposits**.

**Exploration**:
The terrain and **Deposits** a **Team** has discovered during the match. They remain known after leaving **Current sight**.

**Current sight**:
The area presently in sight of a **Team**'s **Units** and buildings. During normal play, the player sees enemy **Units** and buildings only in **Current sight**.

## Weather

**Weather cycle**:
The clock of a **Match mode** that has Storms, the same for everybody: **Calm**, **Omen**, **Storm**, and Calm again. The **Map seed** decides every Storm of a match.
_Avoid_: Season, day, round

**Calm**:
The longest part of the **Weather cycle**, in which nothing threatens. A ring on the screen fills until the **Omen**.
_Avoid_: Peace, clear weather, pause

**Omen**:
The part of the **Weather cycle** before each **Storm**. It names the Storm and marks what its first strikes will hit. A **Side** can ring its bell from here on.
_Avoid_: Warning, **Forecast** (that is of a **Shock**), alarm phase

**Storm**:
The part of the **Weather cycle** in which the **Hazards** of the **Environment** run. Each is stronger than the one before, up to a limit. People in the open come to harm, and **Carts** wait where they are, unless they have a **Lee**.
_Avoid_: Disaster, wave, **Shock**

**Hazard**:
One thing a **Storm** does to what isn't covered from it, such as Rain or Lightning, with what helps against it. An **Environment** lists those of its Storms, and each works the same in every world.
_Avoid_: Effect, danger, disaster

**Ring**:
The marked ground on which something will fall, in the shape of what will fall. Everybody sees it from the **Omen** on, or for as long in a match without Storms, and nothing ever falls outside one. It never touches an **HQ** or closes the last way to one. In one **Storm** every player loses a building to one, or nobody does. Who builds in a Ring they know of is warned and does so at their own risk. **Units** walk out of it before the fall.
_Avoid_: Target, marker, landing zone

**Loose ceiling**:
Ground under the earth where nothing holds the ceiling up. A Quake brings down some of it, each place in a **Ring** of its own. Rock, **Props** and finished buildings hold the ceiling around them. A place that is propped up before the fall stays up.
_Avoid_: Roof (that is of a building), unstable ground

**Prop**:
A cheap building of Planks that holds the ceiling up for six metres around. It is offered only in a world with a **Loose ceiling**.
_Avoid_: Pillar, support, beam

**Rubble**:
The **Deposit** that a fallen ceiling leaves. It closes the way until somebody clears it, and gives Stone.
_Avoid_: Debris, **Wreck** (that fell out of the sky)

**Work Lamp**:
A building that gives light while it has power. In the Hollow Below a Farm grows only in its light.
_Avoid_: Lantern, torch

**Keel**:
The Crystal on a small island of the Broken Sky, which holds it up. A sign above the island says how much of it is left. Below a third the island **leans** and takes no new buildings. Without any it falls in the next **Storm** that still has its whole **Omen** ahead, with everything on it but the people.
_Avoid_: Root, foundation, support

**Bridge**:
The only way from one island to another. Bridges belong to the **Map** and to nobody. All of them close while a Gale is on.
_Avoid_: **Road**, way, crossing

**Walking dune**:
A piece of sand of the Restless Dunes that takes one step with the wind in every **Storm**. A **Ring** shows from the **Omen** on where it will lie.
_Avoid_: moving dune, sand wave

**Buried**:
Of a **Deposit** or a building: a **Walking dune** lies on it. It can't be used and loses nothing. It is free once the dune has gone on or **Workers** have cleared it away.
_Avoid_: destroyed, covered (that is the **Cover**)

**Wreck**:
A **Deposit** of the Breaker Fields that fell from the sky while the match ran. It lies where its **Ring** was, belongs to nobody, and is used up for good. **Workers** **Tear** it or **Take it apart**.
_Avoid_: Scrap pile, debris, salvage

**Tear** and **Take apart**:
The two ways to use a **Wreck**. Tearing gives half of its **Goods** at once and loses the rest. Taking it apart needs about a minute, gives everything, and whatever was asleep inside.
_Avoid_: Loot, harvest, **Clear** (that is the **Fill**)

**Covered ground**:
Ground that something keeps a danger off: the **Lee** in a **Storm**, the shade in a **Flare**, which falls behind whatever gives a **Lee** elsewhere, and the air around buildings where a world has none. Trees, buildings and **High ground** each give a share, and a place is covered once the shares are enough. A building is covered when half of it is.
_Avoid_: **Cover** (that is bought against a **Shock**), protection, aura, zone

**Lee**:
The ground behind something high, seen from where the wind of a **Storm** comes from. Nobody comes to harm there, **Carts** go on and Lightning strikes elsewhere. **High ground**, an **HQ**, a Depot and a **Shelter** each give one, and so do three grown trees together, for a few metres behind them. The **Omen** marks it on open ground.
_Avoid_: Roof, wind break, shadow, safe zone

**Sapling**:
A tree that a **Side** plants from the build menu for a little **Wood**. It gives a **Lee** once it is grown, after about ten minutes, and **Workers** fell it only when told to. A felled tree that comes back is young for as long.
_Avoid_: Seedling, bush, plant

**Shelter**:
A building with places for people to wait out a **Storm** in. An **HQ** has a few such places too. Whoever waits there is no crew and does no work.
_Avoid_: Bunker, garrison, Housing

**Storm bell**:
What calls everybody of a **Side** who isn't in a crew to the nearest free place inside. The **all-clear** sends them back to what they did: the player gives it, or it sounds by itself after the **Storm**. An **Order** goes before the bell.
_Avoid_: Alarm, siren, **Closing Bell** (that ends a Short Economy match)

**Lightning Rod**:
A bare pole that takes the strikes of Lightning meant for lower things around it, and takes no harm.
_Avoid_: Pylon, antenna, conductor

**Warmth**:
What buildings need to work on the Long Frost. An **HQ**, a burning **Hearth** and a **Hot spring** warm the ground around them, and a building at work warms those that touch it, as long as the row begins at one of these. The buildings of **Factions** that don't mind the cold never freeze.
_Avoid_: heat, temperature

**Hearth**:
A building with a fire that burns Coal all the time and warms a ring around it. In a **Storm** of Cold it burns double, or stays low and warms half as far; the player chooses for each. Each **Side** that minds the cold starts with one.
_Avoid_: furnace (that makes **Goods**), heater, campfire

**Cold**:
Of a building: out of the **Warmth**. It works at half its speed and freezes shut after a minute. A **Station** that gathers Coal never gets cold. Also the **Hazard** that harms living people in the open and weakens fires.
_Avoid_: unpowered, **Frozen shut** (that comes after it)

**Frozen shut**:
A building that was in the **Cold** too long. It does no work until it has stood in the **Warmth** for a while. It takes no harm.
_Avoid_: broken, disabled, iced

**Hot spring**:
A **Special place** of the Long Frost that nobody can use up, own or build on. It gives **Warmth** without fuel, keeps the snow away, and only the soft ground around it takes a Farm.
_Avoid_: geyser, well

**Gale**:
A **Hazard** that is all wind: walking against it is slow and with it fast, shots fall short, and loose **Goods** blow away. A **Lee** keeps it off.
_Avoid_: storm (that is the phase), gust

**Timed ground**:
Ground that closes and opens again by a clock everybody can read, such as the mud of the Drowned Moor. Nobody walks on closed ground, and what stands there stops and goes on afterwards. An **HQ** never stands on it.
_Avoid_: dynamic terrain, flooded tile, hazard zone

**Channel**:
Long low **Timed ground** of the Cinder Reach that a **Storm** fills with lava: the one in the middle of the **Map** first, then the ones beside the **HQs**, and so on by turns. Whoever and whatever is there then is lost. A minute after the Storm it is cold again, and its **Deposits** are new and hold half as much again. Close beside one nothing needs fuel.
_Avoid_: lava river, hazard zone, trench

**Lava gate**:
Where anybody can turn the lava away from a **Channel**, for Stone and some seconds of a **Unit's** time. The next **Storm** takes another Channel instead, or all of them when every gate is shut. It opens again with that Storm, and from the **Omen** on nobody can move it.
_Avoid_: dam, sluice, valve, **Gate** (that is a building's)

**Patience**:
A number from 0 to 100 that all **Sides** share on the Old Wanderer, the animal they live on. Mining and felling lower it; Grain, Herbs and planting raise it, and everybody sees which Side did what. The lower it is, the longer a **Storm** lasts. At 0 the next Storm comes within seconds, or in Short Economy buildings close, and it starts again at 50.
_Avoid_: anger, rage meter, reputation

**Tide**:
The clock of the **Timed ground** of the Drowned Moor: low water, when the mud is dry, and high water. Everybody is warned before the water comes. It is no part of the **Weather cycle**.
_Avoid_: flood (that is the **King Tide**), wave

**Washed ashore**:
What happens to a **Unit** that stands on **Timed ground** when it closes: it comes to the nearest open ground, without what it carried and with half its HP. It never dies of that.
_Avoid_: drowned, swept away, killed

**Stilts**:
What keeps a building at work while the ground under it is closed by the **Tide**. They cost Planks, are built once and stay. They don't help against the **King Tide**.
_Avoid_: platform, raised foundation, upgrade level

**King Tide**:
The **Storm** of the Drowned Moor, a flood with a **Gale**: it covers one level of ground more than any **Tide**. In its **Omen** the sea goes out further than ever and lays the richest **Deposits** dry. In Short Economy a **Shock** has the same name.
_Avoid_: tsunami, high water (that is a **Tide**)

**Tank**:
The air a living **Unit** carries in a world without any, about two minutes of it. It fills inside a building and in the air around those of its **Team**. A Unit turns back in time by itself, fills it and takes its job up again, unless it was told to *Go on*. Its **Side** hears when one won't get back in time, and again when a tank is empty. Only then does the Unit lose HP, until it breathes or dies. **Robots** need none.
_Avoid_: oxygen, suit, breath, **Battery** (that is a Robot's)

**Air Post**:
A small building that gives air around it for as long as it has Ice, and uses some only while somebody breathes there. Its lamp goes out with the last of it. Every **Side** whose people carry a **Tank** starts with one.
_Avoid_: oxygen station, refill, beacon

**Flare**:
A **Storm** of the **Mineral Planet**. Its light burns whoever is in the open, the living most, and burns out the weakest building of every network that has **Power**. The shade of **High ground** is safe and always falls the same way.
_Avoid_: solar storm, sunburst, *Flare warning* (that is a **Shock**)

**Dust**:
Every third **Storm** of the **Mineral Planet**. Nobody sees far in it and it harms nobody. **Carts** wait it out as in every **Storm**, and are slow on Dirt roads for a while after it. A **Watchtower** sees through it while its lamp is lit.
_Avoid_: sandstorm, fog, smoke

**Main switch**:
What turns off all **Power** of a **Side** at once, and on again. It exists only where a **Storm** burns out networks, which spares those that are off.
_Avoid_: breaker, fuse, circuit (that is one of three a building hangs on)

## Research

**Technology**:
Something a **Side** can learn once, in a **Match mode** with research. It lets the Side do something new, or changes a rule for it, for the rest of the match. It has a **Tier**, may need others first, and costs **Knowledge** and Goods. What a Side has learned is never lost. One that could do nothing for a Side in this match isn't shown to it.
_Avoid_: Tech, upgrade (that is done to a building), perk, Patent (that is bought at an auction)

**Knowledge**:
What a **Side** has to learn for a **Technology**. The crew of a **Study Hall** makes it of its time, and it comes from the sky, from tests and from **Samples** as well. It goes straight into what is being studied. It can't be sold or moved to another technology, and only an **Archive Vault** saves some up. It lies in the building where that is studied, and is lost with it.
_Avoid_: Science, research points, insight

**Branch of research**:
One of the five parts of the tree of **Technologies**: Industry, Logistics, Survival, Exploration and Statecraft. Always the whole name, or the name of the one that is meant: a **Branch** alone is a Side that was bought out.
_Avoid_: Branch, field, discipline, category

**Study Hall**:
The first building to study in. It holds one **Technology** at a time. A Side has one queue for all its halls, and a hall that is done takes the first of it. Changing what a hall studies keeps the **Knowledge**. If the hall is destroyed or taken, all that lies there is lost.
_Avoid_: Laboratory, university, school, library

**Breakthrough**:
What a **Side** gains by a deed that goes with a **Technology**, such as losing two Units in one **Storm**: it pays half of what is left to pay for it. Each Side can have one for each technology. The deed counts from the start of the match, long before the technology can be studied. Where this world, Map or Faction can't do it, another deed takes its place, or none is shown. What a Side does to itself or its **Team** never counts.
_Avoid_: Eureka, achievement, quest, **Oath** (that is a promise to the public)

**Shared crew**:
One crew that serves two buildings close to each other, once a **Side** knows Swing Crews. One of them works and the other rests; the crew goes over when it has nothing left to work on. Buildings that need no crew share their power in the same way.
_Avoid_: Shift, swing shift, tied buildings

**Everburning Furnace**:
A furnace that makes Metal, Glass and Steel in one batch for the fuel of a single Smelter. Once lit it may not go without fuel for a minute, or it cracks and is gone.
_Avoid_: Blast furnace, eternal furnace

**Deep Pit**:
A building over a used-up **Deposit** that goes on giving a little of its **Good** for ever, as long as Planks hold its roof up. When they stop coming it falls in, and nobody can dig there again.
_Avoid_: Mine, second Deposit

**Drive**:
A building that makes others close to it work without wires: the **Great Wheel**, which water, wind or steam turns, and the **Boiler House**, which burns something. A building on a drive takes nothing from its network.
_Avoid_: Generator (that feeds a network), engine, belt

**Powder Charge**:
What Workers set beside a rock to blow it up for good. The rock leaves the Map, a passage and some Stone stay, and everybody hears it. Ridges and Cliffs are too big for it.
_Avoid_: bomb, mine, dynamite

**Standard Pattern**:
How a **Side** builds more of a type that it has two of: for plain materials only, from a kit that one **Worker** puts up. All buildings of that type then share their faults, so one that is badly damaged stops them all.
_Avoid_: Blueprint, template, clone

**Master's**:
The one workshop of its type where a **Side** has a master: slow, but each batch makes twice the pieces out of the same **Goods**. The master is one **Worker** of its crew, who first has to learn there.
_Avoid_: Quality, masterpiece, expert

**Waystation**:
A small post that holds a little of up to three **Goods** on open **shelves**. It has no **Haulers** of its own: those of the **Depots** and posts close to it put loads down there and carry them on. Whoever stands there alone long enough takes it.
_Avoid_: Depot, outpost, relay

**Link**:
What brings **Goods** from one end to the other without a road and without anybody who walks: a **Hoist**, a **Balloon** or a **Pipe**. The two ends of a Hoist or a Balloon have **shelves** with the same Goods, and a load goes from the fuller one to the emptier one.
_Avoid_: Line (that is a route for **Carts**), connection, conveyor

**Hoist**:
A crane at the edge of a Cliff with a landing at its foot, which is built and falls with it. It lifts and lowers **Goods** between two **Elevation levels**.
_Avoid_: Lift, elevator, crane

**Balloon**:
What flies between two **Masts** with a few **Goods** below it. It stays down from the **Omen** to the end of the **Storm**. In the air anyone with a ranged weapon can shoot it down, and its load falls to the ground there.
_Avoid_: Airship, blimp, zeppelin

**Pipe**:
A **Link** under the ground between two buildings, for one **Good** that flows, for ever. Its trench is open for all to see while it is dug; after that rivals see only its two ends.
_Avoid_: Tunnel, conduit

**Track**:
A way for **Carts** over open ground that costs nothing and is there at once. It is the slowest kind of **Road**, grows over when nobody uses it, and holds every Cart on it fast from a **Storm** until the ground is dry.
_Avoid_: Dirt road, path, trail

**Convoy**:
A **Line** whose **Carts** wait for the clock, leave together and come back together. Fighters can be ordered to walk along.
_Avoid_: Caravan, group, escort (those are the fighters)

**Common Store**:
A **Depot** without **Haulers** that shares its **Goods** with every building close around it, so that nobody carries anything between them. A **Side** can have one.
_Avoid_: Stockpile (that serves a whole Side), warehouse

**Rush Order**:
Once in each **Weather cycle**, a **Side** has all its **Haulers**, **Carts** and idle **Workers** serve one building alone for two minutes.
_Avoid_: Priority, boost, **First call**

**Fork**:
Two **Technologies** of which a **Side** can have only one. To begin with one closes the other for the rest of the match, with everything that needs it, even if the notes on the first are lost. A queue closes nothing until its turn comes. Everybody hears which way a Side has learned.
_Avoid_: Branch, choice, exclusive technology

**Rations**:
How much a **Side** gives all its people: short, normal or a feast. It is chosen at the **HQ** in the **Calm**, once a Side knows Ration Cards. Robots get more or less charge instead.
_Avoid_: Diet, allowance

**Cellar**:
Places for a **Storm** under a building that stands already. Whoever is in it gets meals from the stores of the Side, but nobody comes out before the Storm is over: the hatch is shut.
_Avoid_: Basement, bunker, **Shelter** (that is a building of its own)

**Weather Engine**:
A building with which a **Side** changes the next **Storm** for everybody: it brings the **Omen** on, holds the Storm back or makes it worse in one half of the **Map**.
_Avoid_: Storm machine, weather control

**Stormweed**:
A plant that grows only while a **Storm** is on, out in the open, in a Stormweed Field. All of it is ripe when the Storm ends, lies in the field like **Goods** in an Out-tray, and rots there soon after. In a store it keeps. It is raw food, and fuel for a Generator.
_Avoid_: Weed, storm crop, harvest (that is a Farm's)

**Great Dome**:
A roof of glass on posts over a piece of a colony. **Units**, roads and other buildings have the ground under it, and no **Storm** gets in while it has **Power** and its glass is whole.
_Avoid_: Shield, bubble, **Shelter** (nobody goes into a dome)

**Wounded**:
A **Unit** at zero health that still lives for a minute where it fell, once its **Side** knows Stretcher Teams. Nobody can order it, shoot at it or see through its eyes. A **Worker** can carry it to a free bed, where Medicine makes it whole, or Parts if it is a Robot. It counts as lost only when its time is up. Heroes are never wounded.
_Avoid_: Downed, unconscious, dead, hurt (that one still walks, and gets well by resting)

**Catcher**:
A building that a **Storm** fills with something: a Storm Pole with **Power**, a Storm Basin with Water. A **Worker** has to empty it before the Storm is over, or it is lost. Lightning that a Storm Pole draws leaves no **Strange place**.
_Avoid_: Collector, harvester, trap

**Lee Wall**:
A wall that keeps a **Storm** off what stands behind it. It has a **lee** as trees and high ground have.
_Avoid_: Windbreak, fence, barrier

**Field Camp**:
A tent anywhere on the **Map** that shelters eight and holds a little food. Taken apart, it gives back all it cost.
_Avoid_: Tent, outpost, base

**Sounding Line**:
A building whose crew strikes the ground and hears where a **buried Deposit** lies, farther away with each strike. Everybody hears the strikes. The crew can dig one of them open.
_Avoid_: Drill, seismograph, radar

**Promise**:
An **Offer** of **Goods** that are due before the next **Storm**: half of the price is paid at once, and a Side that is late has broken its word. The technology for it is called Standing Contracts.
_Avoid_: **Contract** (that is a Short Economy job), order, debt

**Border**:
The line from each Border Stone of a **Side** to the next it placed. Everybody has it on the **Map** and nobody is kept out. The Side is told who crosses it where it can see that, and of two Sides the one whose fighters cross first is remembered for it.
_Avoid_: Frontier, wall, territory

**Post**:
The building that a fighter comes back to whenever it has nothing else to do, once a **Side** knows Standing Army: a **Road Gate**, a **Waystation** or a Front Depot. What it uses is brought there, and each stands at a spot of its own. Whoever has one eats for two and can't **Retrain**.
_Avoid_: Garrison, station, guard duty

**Levy**:
All **Workers** at home as fighters for two minutes, once in each **Weather cycle**. Those who shoot take their first shots from a store. Then they go back to the work they had, and what they didn't use goes back too.
_Avoid_: Militia, draft, **Muster** (that is what a Hero does to a few)

**Ear**:
Somebody in a rival's building who tells a **Side** what lies, is made and is studied there, for as long as it pays. Whoever has the building searched finds the ear, and decides from then on what it hears.
_Avoid_: Spy, agent, bug

**Port**:
A **Market Post** that its **Side** has opened for all, once it knows Free Port. Any two others can trade there if their offer says so or they have no other place, one piece in ten stays, and nobody does harm in its circle.
_Avoid_: Harbour, neutral zone, market

**Law**:
What all **Sides** have voted for at an Assembly Table. It holds for everybody until the next **Storm**. Nobody is kept from breaking it, but everybody hears who did, and trusts them less.
_Avoid_: Rule, decree, treaty

**Colony**:
A second **HQ** with a **Tier** and **Needs** of its own, once a **Side** knows Daughter Colony. What stands nearer to it than to the main HQ goes by its Tier, and one closed way of a **Fork** can be open there.
_Avoid_: Outpost (that is a Tier), city, base

**Hearsay**:
What a **Side** learns by keeping something that another Side got from a **Technology** in **Current sight** for a full minute: the technology costs it a quarter less. Two Sides are worth as much each, a third nothing. A **Paper** counts as one Side. Allies count, and what a Faction has for itself doesn't.
_Avoid_: Spying, leak, tech stealing

**Paper**:
A **Good** with all that is written down about one **Technology**. The crew of a study building copies it from what its **Side** knows, or from the notes that lie there. It is carried, kept, traded and stolen like any other Good. Whoever reads one at its own desks uses it up and has as much from it as from **Hearsay** of one more Side.
_Avoid_: Blueprint, book, document, scroll; "paper" for the technology that is being studied

**Sample**:
A **Good** that an expedition finds at a **Strange place** and brings home. A study building uses it up for some **Knowledge**.
_Avoid_: "sample" for the Goods that a technology costs (those are its Goods), specimen, artefact

**Strange place**:
A spot on the Map where a **Field Laboratory** finds **Samples**: once, and only for the first **Side** that looks. Each world has its own kinds, such as the scar of a lightning strike, a used-up **Deposit** or the edge of an opened **Glade**. A Side knows of one once it has seen it.
_Avoid_: Anomaly, point of interest, ruin

**Great Study Hall**:
A **Study Hall** that was made greater in place. Its crew studies two **Technologies** at once, with **Power** and as long as it has comforts.
_Avoid_: University, academy

**Observatory**:
A building whose crew learns from each **Omen** and each **Storm** while its dome is open. A Storm may hit an open dome.
_Avoid_: Telescope, weather station

**Field Laboratory**:
A tent beside a **Strange place** in which two people look for **Samples**. The same two pack it and carry it on.
_Avoid_: Camp, expedition (that is the trip)

**Testing Range**:
A building that uses up **Ammo**, **Mana** or Engines for **Knowledge**. Everybody hears each test and sees where it was.
_Avoid_: Proving ground, shooting range

**Archive Vault**:
A building that keeps a **Paper** on whatever its **Side** has begun, so that the notes go on from there when the building with them is lost. It also keeps some **Knowledge** while nobody has chosen what to study.
_Avoid_: Library, archive, bank

## Trade between Sides

Terms of Long Combined. What Short Economy trades is under **Market**.

**Offer**:
This for that, so many times, from one **Side** to another, with yes or no as the only answers and a minute to give one. It can hold **Goods**, or places in a **Shelter** during an **Omen**. It says who bears it when Goods are lost on the way.
_Avoid_: Bid, contract, treaty, proposal

**Deal**:
An **Offer** about **Goods** that got its yes. The **Carts** of one **Side** drive for it, round after round, until both have what was agreed or it is called off.
_Avoid_: Trade route, **Contract** (that is a Short Economy job), alliance

**Market Post**:
The building of Long Combined where two **Sides** give **Goods** for Goods. The part of its owner waits on the counter until the **Carts** of the other bring theirs, and a flag shows who comes there. Goods can be given away without one.
_Avoid_: Market (that is Short Economy's), shop, trading post

**Lodging**:
Places in a **Shelter** or **HQ** that a **Side** keeps for people of another until the **Storm** is over. The game calls those people guests: nobody can attack them inside, nor for a while on their way home, nor when the building can't keep them any longer, and their own **Side** can call them out.
_Avoid_: **Guest** (that is a player who joined a **Host**), asylum, garrison

## Simulation

Terms for how the game runs a match. They name code, so they keep their code spelling.

**Simulation tick**:
One fixed step of the match (ADR 0009). All gameplay advances in whole ticks; orders apply only between them.
_Avoid_: Frame, update

**EntityId**:
The number that names one **Unit**, building or **Deposit** of a match. It is never reused, and it is the same on the **Host**, on every **Guest** and in a **Replay**.
_Avoid_: Net id, node id

**MatchRunner**:
What runs a match one **Simulation tick** at a time with its order sources: the **Bots**, a **Replay**'s recorded **Orders**, and the **Orders** players give.

**MatchView**:
What one player or **Spectator** may know of the match at one **Simulation tick**, with **Fog of war** applied. The game draws only MatchViews.
_Avoid_: Snapshot (that is a MatchView sent to a **Guest**)

**Observe**:
To make a **MatchView** from the match for one viewer.

**Keyframe**:
A full saved state of a match at one **Simulation tick**, used by a **Replay** to seek without re-simulating from the start.
_Avoid_: Snapshot (that is a **MatchView** sent to a **Guest**), checkpoint

**NetworkRole**:
Whether this machine runs a **Solo match**, hosts a **LAN match** or joins one as a **Guest**. Only a Solo match or a **Host** runs the simulation; a Guest draws the MatchViews the Host sends.
_Avoid_: Match mode

## Player help

**Field Guide**:
The illustrated, read-only guide to playing a first match, from surveying the map to attacking the enemy **HQ**, with a page for each **Faction** and one for Short Economy.
_Avoid_: Tutorial, manual, **First-match hint** (that comes up by itself in a match)

**First-match hint**:
A short text that explains something in Short Economy at the moment it first happens to a player: a **Claim**, a sale, a **Charter** and a **Final Call**. Each comes once and can be closed.
_Avoid_: Tutorial, tip, notice
