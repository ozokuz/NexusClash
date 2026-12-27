# Long Combined

One match, about two hours, one colony that starts as a tent and ends as a city with a timetable. You build it, feed it, light it, hide it from the weather every ten minutes, and defend it from people who are doing the same thing next door.

The most important idea: **Goods are somewhere**. There is no Stockpile. Every plank is in a tray, in a Depot or on a road, and it takes time to move it. So everything you own can be late, stuck or stolen. That one rule gives the builder something to solve and the fighter something to attack, and both of them look at the same road.

## How a match runs

A match has two clocks. The Weather cycle turns every ten minutes and makes everybody stop and look up. The Tier of your HQ moves only when you are ready, and each step makes the colony stronger and harder to please.

### The shape of two hours

You don't get more of the same worry. You get a new worry, and the old one stays.

| Tier | Usual time | Units | It feels like | You worry about |
| --- | --- | --- | --- | --- |
| I, Outpost | 0 to 20 min | 8 to 20 | Camping, with a deadline | Is there a bed and a meal for everyone before the Storm? |
| II, Settlement | 20 to 50 min | 20 to 40 | A village that has found out about traffic | Why has the Smelter stopped *this* time? |
| III, Town | 50 to 90 min | 40 to 60 | A machine with people in it | What happens if they cut that one road? |
| IV, Capital | 90 min to the end | 60 to 80 | Everybody can see how you plan to win | Can I hold on for ten more minutes? |

The Units column counts Workers and fighters together, and its upper number is the Unit cap of that Tier. Every fighter is a person who isn't hauling. A Faction with few, large Units has its own numbers.

The table shows what we aim at. A plan in code that only gives Orders (`GrowingColonyTests`) plays slower than that. It becomes a Settlement after 16 to 26 minutes, and as Elarans on the Mineral Planet after 25 to 48, or in one run of four not at all. It becomes a Town after 62 to 92 minutes in 10 of 16 runs, and a Capital in 1 of 16, after 152. It waits for Bricks and Glass, for Comforts through a whole cycle, for Depots and for Generators. Whether the game or these times should change is still open.

Inside one Weather cycle the rhythm is always the same: plan and fight in Calm, run in the Omen, mend and think in the Storm. A two-hour match has about twelve of these, so there are twelve chances to be ready and twelve to be caught.

### An example match

Three Sides on the Forest World. You play the Elarans, a friend on the LAN plays the Clankers, and a Bot plays the Gilded Mire, the toads with the money. All five Victory conditions are on.

- **0:00, the tent.** You have eight Workers, one Cart and some crates. You put the first Wood Station at the edge of the trees and leave three trees standing beside the HQ, because they are your roof.
- **0:07, the first Omen.** Two Workers are still at the Berries. You think they will make it. They come back wet and hurt, and lie in the HQ for a minute. The first Storm is a weak one. You still remember it.
- **0:21, Settlement.** The last ten Tools go into the HQ. It is closed for ninety seconds while it grows. Your friend's Minimap shows that, and yours shows that the Clankers already have two Generators and a lot of smoke.
- **0:34, a small raid.** Four Guards and Captain Maren walk to a Clanker crossing, break two pieces of road and carry 16 Metal home from the Depot beside it. It costs you four minutes of four people. At 0:39 you find out that those were the four who picked the Berries.
- **0:47, the jam.** The Smelter has stopped. You click on it. It says: *no Coal. Coal is on a Cart. The Cart is standing at the crossing. The crossing is blocked by a Cart with logs.* All your roads meet at one point, and that was neat at 0:15. You build a second road around it.
- **0:58, Town.** There is Bread now. People like Bread. In ten minutes they will be unable to live without it.
- **1:08, a friendly offer.** The Bot sells you 40 Bread, cheaply, and asks for Coal. You sell it. You don't ask why toads need so much Coal.
- **1:14, a road.** The Clankers are building a road toward your Coal pit, with a Depot at its end, and Ammo in the Depot. Nobody builds that road for the view. This is a siege, and it starts with paving.
- **1:21, the siege.** Twelve Combat robots stand on your Coal road, just out of reach of your towers. Your Coal is cut, and the Smelter goes cold. You don't attack the Robots. You send six Guards around the hill to the one Charging Station behind them.
- **1:28, rain.** The Omen comes and the Robots turn for home, with batteries that no longer reach that far. When the rain stops there are seven grey statues on your road, and the siege is over. You find that you have paved Clanker land right up to your door. You keep the road.
- **1:38, a bell.** The toads are a Capital, and they have started a Wonder. So that was the Coal.
- **1:44, Capital.** You go for Prosperity: Bread, Clothes and Brandy in the Commons, and everybody Proud. Now it has to stay like that through three Storms.
- **1:46, envy.** The Clankers put Bread, Clothes and Brandy into a Commons of their own. They can't eat any of it. They have it on display, and now your people have seen somebody just as rich. You buy Fizz from a Trader in the middle of the Omen, and it reaches the Commons with twenty seconds to spare. At 1:50 the first Storm ends, and a lantern goes on over your Capital.
- **1:52, the Nexus.** The twelfth Core goes in. A bell, a pillar of light, a clock: ten minutes. Your friend writes: *truce?* You don't need to write back.
- **1:57, two armies on one road.** The Robots shoot, your Guards hold the door and three Workers carry out Nexus Cores like stolen pianos. The clock stops with five minutes left. The second Storm finds everyone outside, on the wrong side of the Map, hiding in a toad's Shelter.
- **2:10, the third Storm ends.** The Commons is still full. The Clankers were so busy with the Wonder that nobody counted your loaves. You win with Prosperity. Your friend says that they would have needed only one Jewels. They will say it again tomorrow.

## Fighting in a long match

It is Short Combat with the same Units, Heroes and Orders, about a fifth slower. The big difference is what stands behind the army. A battle takes two minutes. Preparing it takes ten, and those ten are visible.

### A slower army

Units walk at about four fifths of their Short Combat speed and have about a quarter more health. So a fight lasts long enough for someone who was busy with a Bakery to notice it and come.

- **How it works:** fighters carry a **Pack**: a full Magazine and two meals, enough for ten minutes. An empty Pack doesn't kill anyone. A hungry fighter doesn't recover health and hits at half speed. An empty Magazine is just a person with a stick.
- **As built:** weapons, abilities and healing are slowed to four fifths too; armour is not. Every text shows the slowed numbers. A new fighter has eaten once, and its Magazine and Pack are empty: it fills them at home first. A meal lasts five minutes, so whoever leaves with a full Pack has ten to fifteen. A stick does a quarter of the damage and reaches as far as an arm. What a Faction eats is its own upkeep, and Clankers eat nothing: a Robot runs on its battery. Drummers and Workers carry no Pack. Fighters inside a building get hungry too, and eat what is brought from a store nearby, or one of the crew goes for it (see Food). Auto-rearm is on from the start. With it, a fighter goes to the nearest place that has what it needs when its Magazine is empty or it is hungry, and for less than that only when the place is near and nobody has hit it lately. Then it returns to its post. The panel says for how many minutes a group is supplied, going by whoever has the least left, and how many are hungry or without shots. Shots don't count as minutes, because they last until there is a fight.
- **You decide:** how long to stay. A fight that you could win in minute eleven isn't worth starting in minute nine. Turning around in time is a skill in this mode, and running away works, because a retreating army isn't much slower than its hunters.
- **A rival's answer:** wait. Give up a Watchtower, then another, and let the clock in their Packs do the work.

### When a raid is worth it

A **raid** is a few Units, a few minutes and one target. Raiders don't need to destroy buildings. Every Unit can pick up one armful of four Goods from a tray, a Depot or a Cart, and walks home slowly with it.

- **How it works:** what is destroyed doesn't vanish. Goods fall as crates and lie there for two minutes, and anyone may take them. A raid on a full Depot starts a race with crates in it.
- **As built:** a destroyed building or Cart leaves half of what it held, and one that is taken down leaves all of it. Of Sawdust on a heap nothing is left, because it burns. Alt and a right-click robs, and a plain right-click attacks. It takes five seconds beside a building or a Cart without being hit, and a Cart that is robbed stands still. A raider who is attacked there strikes back, but never leaves its raid to go after anybody. Raiders take what there is most of, and waste only where there is nothing else. They bring it to the nearest Depot of their own at three fifths of their speed and then wait for the next Order. Haulers fetch the crates in their circle by themselves, before nearly everything else; if a raider reaches for the same crate in the same moment, the hauler gets it. The owner is told as soon as somebody starts. A building may be raided from memory: only on the spot do you see whether it is still there. The Blackquill's Pilferers carry eight, lose no speed and go back for more.
- **You decide:** what it is for. *Steal:* hit a Depot, and leave with your arms full; *Stop:* break one road piece at a crossing, or one Pylon, and be gone before anyone comes; *Pull:* make a noise at one end, so that the army goes there.
- **A rival's answer:** a Watchtower that sees you coming, a Road Gate that is closed, or simply Lean trays with nothing in them. The best defence against thieves is to be poor at the right moment.

| Moment | Who is weak | Why a raid pays |
| --- | --- | --- |
| Start of Calm | Everybody | People are hurt, trays are empty, and gates are open |
| Middle of Calm | Whoever has sent out a crew | Half of their people are at a Glade |
| While an HQ grows | That Side | Its HQ is closed, and the bill was just paid from its Depots |
| Omen | The Side with long roads | The last Carts come home full, and nobody guards them |
| Storm | You, mostly | Your raiders suffer as much. It pays only for a Faction that likes the weather |

Count the price too. Six Guards away for four minutes are six Workers who didn't haul. That is about a hundred Goods on foot. If the raid costs the rival less than that, you have raided yourself.

### Siege of a supply line

![Raiders burn the first Cart of a convoy while Guards close the road in front of the Ammo](art/long-combined/supply_raid.webp)

You rarely attack a city. You attack what feeds it. A siege in this mode is an army that stands on a road and stays there.

- **How it works:** in four steps, each of which the other side can see. **Build:** a road and a Depot, close to the target. **Fill:** Carts bring Ammo or Mana, and Rations. Near a friendly Depot with these Goods, fighters fill their Packs again. **Cut:** the army takes one crossing or Pylon and holds it. **Wait:** the defender's trays run out one after the other, in the order you hoped for.
- **You decide:** how close to build. A near Depot keeps the army fed and is easy to burn. A far one is safe, and your fighters spend the siege walking.
- **A rival's answer:** three good ones. Attack the *attacker's* road, which is longer than your own. Hold out on Hoard trays, and wait for the Storm to send them home. Or build another way around, because a road is cheaper than a battle.

Buildings mend themselves from their own trays while they have Planks, Bricks or Metal in them. An HQ that is still supplied is almost impossible to take. An HQ that has been cut off for one Weather cycle is an old house with a flag.

**As built:** a damaged building opens a small tray for Planks, Bricks and Metal, and haulers fill it. One Good mends 40 HP. An HQ mends from its own Goods, even under attack; other buildings wait until nobody has hit them for a while. A building outside every circle doesn't mend unless somebody carries the Goods there. Waste heaps and what belongs to nobody mend for free.

### Ammo, Mana and Rations to the front

In Short Combat a Unit rearms from the Stockpile. Here someone has to carry the shell.

- **How it works:** Units Rearm at any friendly building that has their Good in a tray: a Munitions Factory, a Mana Well or a Depot. Turrets and Arcane Towers have small trays of their own and must be on somebody's route. Set a Depot to **Front**, and the haulers fill it with Ammo or Mana first, then Rations, then everything else.
- **As built:** the kitchen that cooks their food counts too, and so does an HQ. A fighter who stands beside any of these takes what it needs without being told. Half of the room at the Front is for what the Side's fighters and Turrets fire, and a quarter for food. Its haulers take that from the Out-trays in its circle, and otherwise from another Depot at most twice as far away as a circle reaches. From farther away it takes a Line. An HQ can't be set to Front. The **Front Depot** is a small Depot of ten Planks that is at the Front from the start.
- **You decide:** how much to leave outside. A Front Depot with 60 Ammo is a whole battle. It is also 60 Ammo for whoever takes it, if they shoot the same thing. Guards don't, and that is worth thinking about.
- **A rival's answer:** let the Cart through once, see where it goes, and be there next time.

## Tiers

Upgrading the HQ is a delivery, not a click. You start it, a **bill** appears on the HQ, and Goods from all over the colony must be hauled to that one door. A bill has lines, and some lines let you choose what to pay with. That is how one bill works on ten worlds.

When the last crate arrives, the HQ closes for 90 seconds. It stores nothing, heals nobody and shelters nobody. Every Side hears a bell and sees where.

**You can't go back.** A higher Tier means people who expect more, forever. The Side that hurries to Town with one Bakery has a Town's appetite and an Outpost's kitchen.

A second HQ can be built from Settlement on. It works as a large Depot and keeps you in the match if the first one falls, but it has no Tier of its own. If the main HQ is lost, the second one takes over one Tier lower. Buildings you already have keep working.

- **As built:** haulers bring the bill before anything else, and Carts can bring it too. You may change what a line is paid with until the last crate arrives. What was brought and is no longer asked for goes back into the HQ, and so does everything when you take the bill back. If the HQ is destroyed, half of what lay on its bill falls as crates, like that of any other store, and the rest is lost. If you dismantle it, all of it lies there as crates. Raiders can rob the HQ's own store, also while it is closed, but not the bill.
- **As built:** the HQ closes once the bill is paid and all needs are met, those of the Tiers before included. Beds, meals, upgraded Houses, safe Storms, comforts and the mood after the last Storm are counted. So are the charge, dry places and Maintenance of the Clankers. The panel lists all of them. Until you begin, it also says what the Tier opens and what your people will always expect from then on. A Storm that harms nobody, such as Dust, doesn't count as a safe one. While places in the HQ are kept for another Side's people, it stays open until the Storm is over, and the panel says that too.
- **As built:** what a Tier opens is asked only when something starts. After a fall to a lower Tier your buildings go on working and finish what they began, but you can't place more of them. The oldest finished HQ takes over, and an upgrade that was going on is lost. The small dynamo of the Clanker HQ runs on while it is closed.
- **As built:** a building your Tier doesn't open shows the name of its Tier on its card. A Faction can have its own names, caps, bills and needs. Five have their own bills besides the Clankers: Snaggletooths, Gorrakai, Blackquill, Cinderhoard and Combhold. All living Factions share the four halls below, and the Clankers have four of their own.

### Outpost

![A canvas hall on a plank floor, with crates, a camp fire and the signal mast](art/long-combined/hq_outpost.webp)

A tent on a floor, and that floor is the luxury. Everyone is close enough to shout, and you know each Worker by their job.

- **Bill:** none. You start here with an HQ, eight Workers, one Cart and crates of Wood, Stone and food.
- **Needs:** a bed and a meal for everyone. For Clankers, charge and a dry place.
- **Opens:** Depot, Granary, Shelter, Watchtower, Road Gate, Dirt roads, Wood, Ore and other stations, Planks, Metal, Tools, Ammo and Mana, the first fighters, and the Study Hall. Clankers also start with small Generators, Pylons and Charging Stations.
- **The choice:** the first Tools. They pay for the Settlement, or they make your buildings faster. If you hold them back you are late. If you don't, you are slow.
- **As built:** the crates hold 40 Rations, which is about 25 minutes for eight people. Clankers get none.
- **Rivals see:** a small camp. The only useful secret now is where you gather, so expect a visitor with a stick.

### Settlement

![A timber hall with a bell, and the old tent beside it as a store](art/long-combined/hq_settlement.webp)

The hall has walls, a bell and an opinion about noise. The old tent is now the store room. This is where the first real roads appear, and with them the first real traffic.

- **Bill:** 40 Planks **or** 20 Metal, 40 Stone, 10 Tools.
- **Needs:** all of the above, and one Storm in which nobody was left outside.
- **Opens:** Cart Yard and more Carts, Paved roads, small Generators, Pylons and Accumulators for everyone, Bricks, Glass, farms and Bread, Medicine, Commons and Infirmary, Market Post, the second HQ, and Hero Homes.
- **As built:** also the Hothouse, the Boar Pen, the Weaver, the Still and the Fizz Works. On the Mineral Planet buildings, Bills and the opening Goods have Petrified Wood wherever they have Wood elsewhere, so every Tier can be paid there. The hothouse grows Fibre and Herbs there from Town on. Clothes wait for Town, although the Weaver doesn't.
- **The choice:** Metal is quicker to find in one place, but it is also your first four fighters. Paying in Planks says that you feel safe. A rival who counts your Guards will know which one you did.
- **Rivals see:** a bell and a mark. For the next 90 seconds your HQ helps nobody. Many first raids start exactly now.

### Town

![A stone hall with a clock tower and a loading bay](art/long-combined/hq_town.webp)

There is a clock, so people can now be late. A Town no longer fits into your head. You look at the flow view more often than at the houses.

- **Bill:** 40 Bricks, 20 Glass, 15 Tools.
- **Needs:** one comfort delivered for a whole Weather cycle (three quarters of it is enough), and half of all Houses upgraded.
- **Opens:** Rail-bed, large Generators, High Pylons, the *Bigger* and *Cleaner* upgrades of [Production chains](production-chains.md), Parts, Steel, Engines, Instruments and Clothes.
- **The choice:** the Glass must travel, and one in five breaks on a Dirt road. So you pay in Stone for a Paved road first, or pay for 24 Glass and use 20.
- **Rivals see:** the bell, and from now on your clock tower through the Fog of war, on High ground or not. A Town can't hide.
- **As built:** the Minimap shows the HQ of a Town or a Capital to everybody from the moment it is one, wherever it stands. In the world its tower looks out of the Fog too, as a dark shape. It says nothing else: not what is around it, nor what the building is doing.

### Capital

![A domed hall with columns, two wings and a siding with a loaded wagon](art/long-combined/hq_capital.webp)

It has columns. Nobody asked for columns, and everyone is proud of them. From here on you aren't growing, you are finishing.

- **Bill:** 15 Steel, 3 Engines, and 12 Clothes **or** 6 Instruments.
- **Needs:** two comforts for a whole Weather cycle, and no Grumbling when the last Storm ended.
- **Opens:** Nexus Cores, the Nexus itself, Tier IV research, Discovery and Prosperity.
- **The choice:** those three Engines could be a large Generator now, and Instruments are what research and Cores want next. Whatever you pay with is what you will be short of when you get there.
- **Rivals see:** a bell for you, and a new line on everybody's screen: which Victory conditions you have progress in. The polite part of the match is over.

## Hauling and roads

Hauling has two layers. **The last short walk sorts itself out. The long road is yours.** People near a Depot carry what is needed without being told. Between Depots, Goods travel only where you have drawn a line.

The trays of a building, their three sizes and the First call flag are explained in [Production chains](production-chains.md#in-tray-and-out-tray). This group is about everything between two trays.

### Depot circles

A Depot has a circle of about twelve cells. Every building inside is served by that Depot's haulers. The HQ is your first Depot.

- **You see:** one circle on the ground when you place it, and thin lines to every building it will serve. A building in no circle has a small grey hook over the door.
- **You decide:** how many Workers haul for each Depot, from none to six, and how they work. A person on foot carries four Goods. They choose jobs by a simple rule: first the First call flag, then the emptiest in-tray, then the fullest out-tray.
- **Goes wrong:** circles that overlap share the work and nobody feels responsible. Circles that are too large mean a long walk for every single sack. If the lines are long and thin, you need a second Depot, not more haulers.
- **As built:** where circles overlap, a building belongs to the nearest Depot, so somebody is always responsible. Haulers are the idle Workers in the circle: a Depot takes the nearest, up to its number, and any Order takes them away. One who then stands idle in the circle again is taken again; set the number to none, or crew a building, to keep people out of it. The HQ and each new Depot start with two. When the Depot has none of a Good, a hauler takes it straight from the out-tray of a neighbour to the in-tray that wants it. An in-tray that is at least half full waits until there is a whole load for it, so nobody walks with one Plank. Goods that already hurry to a building count as there. If a hauler finds no way to a building, all of them leave it alone for ten seconds. One that can't get back to its Depot either is shut in, and somebody else takes its place. Placing a building costs nothing at first: its bill has to be carried to the site, and Workers get as far as what is there. Goods carried by somebody who dies fall to the ground as a crate. A Depot keeps room for 40 of each Good that comes to it again and again, by a line or from its circle. Without that rule the Good that was made fastest filled the HQ in five minutes, and every colony stood still behind it.

### Lines between Depots

A **line** is a standing order: this Good, from this Depot to that one, with this many Carts.

![A loaded Cart with its driver](art/long-combined/cart_loaded.webp)

- **You see:** the line on the ground, with a number for what arrived in the last cycle. Real Carts drive on it. A Cart carries twenty Goods, five times what a person can, needs one Worker to pull it, and can't leave the road.
- **You decide:** what to **keep**. Each Depot has one row of small sliders: *keep 30 Coal here*. A line never takes the last 30. Everything about winter, war and surprise is in that row.
- **Goes wrong:** you set up a line for Ore and forget the way back. The Carts drive home empty, and half of your road is used by nobody's Goods. Drag a second Good onto the return trip and it is as if you had built a second road.

Every Side starts with one Cart. The Cart Yard makes more. The technologies for convoys, posts at the roadside and driving over open ground are in [Research](research.md#logistics).

### Three kinds of road

Roads lie on the Build grid. One cell of road has two files, one for each direction. A road belongs to the ground, not to you: **anyone can use it, enemies too.**

| Road | Costs per cell | On foot | Carts | Its catch |
| --- | --- | --- | --- | --- |
| Dirt | Nothing, but somebody must dig it | A little faster | Normal speed | Mud in the rain. Glass breaks |
| Paved | 1 Stone or Brick | Faster | Half as fast again | It is good for every army, not just yours |
| Rail-bed | 1 Steel for four cells, and Planks | No help. They walk beside it | Three times as fast | Can't be crossed, except at a crossing you build. Turns need space |

- **You see:** your road types at a glance, and wear on the busy ones.
- **You decide:** where the good road ends. A Paved road to the front brings your Ammo in two minutes. It also brings their army to your Granary in two minutes. You can tear up a piece of your own road at any time, and people do, at midnight, swearing.
- **Goes wrong:** Rail-bed through the middle of a Town. It cuts the Town in two, and everyone who lives on the left works on the right.

You draw a road by dragging, pay for all of it at once, and Workers lay it cell by cell. The nearest HQs and Depots pay, and only those a Worker can walk from to the road; what you take back before it is laid lies there again. So a plan carries no Goods across the Map. If that Depot has fallen since, a part of its share lies in crates where it stood. It goes up and down only on Ramps. Rail-bed that would shut in a Unit, whoever's it is, can be walked over until it has left. Workers can tear up any road you see, yours or not, and nothing comes back.

**Clankers** are slow off the road, and carry Goods from one building to another only where a road joins the two. They pay for each piece, Dirt too, and it is there at once. What a Robot gathers it may bring to its own station over open ground, and fighters walk anywhere, slowly. (They were meant never to leave the road. But then the first Workers can't get from the HQ to the trees, and no army reaches an enemy who has no road.) **Elarans** walk anywhere and dig Dirt for free. The other Factions say in their own entry what they do.

*Not in yet:* that Rail-bed needs space to turn, wear on busy roads, and mud.

### Junctions and jams

![Four full roads meet at one crossing, and the Cart in the middle has lost a wheel](art/long-combined/road_jam.webp)

Two files pass each other without trouble. A crossing is different: it lets **one Cart through at a time**. That is the most important number in your Town, and it isn't written anywhere.

- **You see:** Carts that stand in line with their lanterns on. In the flow view the crossing turns from grey to yellow to red, by how long the last Carts waited.
- **You decide:** how to fix it. *Spread:* move the crossing apart into two; *Right of way:* put up a sign, and Carts on that road go first, while the others give way for up to ten seconds; *Bypass:* a second road for the one Good that doesn't need to come through the centre; *Better loads:* fewer, fuller Carts.
- **Goes wrong:** a Cart breaks down, or is attacked, on the crossing itself. Everything behind it stands. A Worker needs ten seconds to push it aside, if there is a Worker, and if they can get past the Carts.

A Cart never enters a crossing unless there is a free place behind it. So a ring of roads can get slow, but it can't lock itself for ever. If a Cart has waited for a full minute, it looks for another way, and turns around for it if it must. When there is none, it pulls over, lets the others by, and then goes first ([ADR 0027](../../adr/0027-carts-hold-places-on-the-road.md)).

- **Cost to build:** medium. Carts follow the road from cell to cell and keep a place in the queue. They don't use the free walking and avoidance that other Units have.

### Why has it stopped?

This is the most important screen in the mode. If the player can't see why something is stuck, hauling is only punishment.

- **You see:** one small sign on any building that stands still, and never more than one: the *first* reason. Click it, and it tells the whole story as a chain, with the camera ready to jump: *Toolmaker: no Planks. Planks: 12 in the Sawmill, nobody to carry them. East Depot: 2 haulers, both on a long walk to the Farm.*
- **You decide:** at the end of the chain are one or two buttons that would help, such as *add a hauler* or *show the crossing*. They do nothing clever. They save you the search. A missing road has no button: where it goes is yours to choose.
- **How it works:** amber means somebody has to do something. Grey means you wanted it so, or it will pass. Something that is already on its way gets no sign. Two buildings that wait for each other say so. A chain never names what your Team can't see.
- **Goes wrong:** ten signs at once. The alarm list counts them by cause. Hold one key for the **flow view**: houses go grey, Goods become coloured dots on the roads, and the ten signs become one red crossing. It is nearly always one crossing.

The Bots use the same chain to find their own mistakes. If a Bot has a jam, it really has a jam.

## Power

Power is a network, not a Good. It is made in Generators, goes through Pylons and is used the moment it is made. You can't carry it, but you can cut it.

The Clankers need it from the first minute. Everyone else meets it at Settlement, and could live without it. They won't. The Clanker HQ has a small dynamo that burns nothing and never stops. It makes enough for the first four machines near it, and it feeds and carries like a Pylon.

### Generators and fuel

![A small Generator with its firebox, flywheel and coal bunker, and the Pylon that takes the power away](art/long-combined/power.webp)

A Generator burns what you bring it. Its fuels are in the table in [Production chains](production-chains.md#fuel). It makes a fixed amount of power while it burns, whether anybody uses it or not. A small one costs 20 Stone and 10 Metal. A large one needs 2 Engines and makes as much as five, for the fuel of four. A new one lights with its first fuel.

- **You see:** smoke. A Generator that is running can be seen as a thin column through the Fog of war, on ground a rival has explored. They don't see what stands there. They see that someone is warm, and only roughly where.
- **You decide:** *One big plant:* one Coal line, one crew, one very good target; *Many small ones:* each near its users, and each with its own Cart to wait for. You can also shut one down by hand to save fuel or to look poor.
- **Goes wrong:** the fuel comes on a road that is lit, guarded and paved with the power of this same Generator. When it goes out, it needs a **cold start**: two Workers turn the wheel for 30 seconds. Whoever hauled or pulled a Cart before goes back to that afterwards. If all of your Workers are Robots with flat batteries, that is a longer story.
- **As built:** the cold start is an Order, never automatic. A Generator that lives from by-products such as Sawdust goes out each time they run short, and stays out until you send two Workers. Give it a fuel that keeps coming, or a Hoard tray.

### Pylons and islands

A Pylon reaches the next one within eight cells and feeds all buildings within four, counted from edge to edge. Each building hangs on the nearest Pylon. It costs 4 Planks and 1 Metal. High Pylons, from Town, cost 2 Parts, reach twice as far and stand on Cliffs without complaint.

- **You see:** real wires. A dead piece of network hangs dark, and its Pylon lamps are off.
- **You decide:** whether to close the ring. A single row of Pylons is cheap, and one broken Pylon turns off everything behind it. A ring costs a third more and survives one hole.
- **Goes wrong:** a cut makes two **islands**. Each lives from what it has. The island with the Generators has too much power, and the one with the Infirmary has none. Lightning does this too, and doesn't even want your Metal.

### Three circuits

When the network is short of power, something must go off. You decide beforehand, and not during the fight. Each building is on one of three circuits: **Vital**, **Work** or **Rest**.

- **You see:** the lights go out street by street: first Rest, then Work, and Vital last. The bar at the top of the screen shows made, used and stored power as three simple columns.
- **You decide:** who is Vital. Charging Stations, Turrets, warmth, the Infirmary: everybody has a good reason. If you put everything on Vital, then in a shortage everything there slows down together. That is called a brownout. It is your own fault, and it is very fair.
- **Goes wrong:** Rest means the lamps in the Houses and the Commons. Nobody dies from it. After one evening in the dark, morale falls a step, and that is Tuesday's problem.

### Power for the living

A Clanker building without power stands still. A living crew can always work by hand. For them, **power replaces hands**: a powered building needs half its crew for the same speed. With a full crew it takes no power at all. Fields and pens have no machines, so power does nothing for them.

- **You see:** two people at the machine instead of four, and a humming box on the wall.
- **You decide:** what to do with those free. With Generators at Town you can bring twenty people from machines to fields, walls or the front. You are now burning Coal instead of Bread.
- **Goes wrong:** you Retrain those twenty people into Guards and send them away. Then someone cuts the Coal road. Every factory now needs its full crew, and the full crew is forty minutes of growth and one hill away.

### Batteries

Each Robot has a battery for about eight minutes of work, or twelve of standing around. Driving with a load costs double. At a fifth, it leaves for the nearest Charging Station by itself, unless you turn that off, exactly like Auto-rearm. One with a load brings it in first, as long as a tenth is left. The dynamo of the HQ has two pads at its wall, a little slower than a station, so a new colony is never stranded, and a Bot gets by without a station. Who waits for a pad uses nothing.

- **You see:** a thin bar over a Robot only when it is under a half. A sign when it won't get to a station in time, and why. The ground shows how far each Charging Station and the HQ reach when you place a building or a road.
- **You decide:** the last trip. *Go on* gives an Order that ignores the battery. The Robot finishes the job and stops where it stands.
- **Goes wrong:** a **flat** Robot isn't destroyed. It stands there, in the way, and everyone can see it. A friend with enough can give it a tenth of their own battery, and then it goes on with what it did. Anybody can push it off the road in ten seconds, and a Cart that wants to pass does that by itself. An enemy can carry it off with two people, and get Metal and Parts for it at home. A road with three flat Robots on it is a jam, and it is also a shop.

For a Clanker army the battery is the Pack. A siege needs a row of Pylons to the front, or a Charging Station with an Accumulator that is filled at home. Both can be seen from far away. An army of Robots is never lost in one big battle. It is lost because someone found the plug.

## Needs and shelters

Living people want three things: a meal, a bed and something to look forward to. They never ask for all of it at once. They tell you the most urgent thing first, in one line, and are quiet if it is done.

### Food

One meal per person every five minutes. One Rations or one Paste is one meal, and Bread is food and a small comfort. Raw food works too, two for a meal, and nobody thanks you.

- **You see:** a number of minutes, not of Goods: *food for 14 minutes*. It counts what is in the Granaries, not what is in a Cart somewhere.
- **You decide:** how many minutes are enough. Before a Storm, everyone goes for twelve. A Side with twenty minutes has too many people in the kitchen. A Side with six is brave, or was robbed.
- **Goes wrong:** at zero nobody dies. People work at half speed and look for food themselves, in the Berries, in the Omen. Nobody arrives. Morale falls a step every cycle.

- **As built:** food counts once it lies at an HQ, a Depot or a Granary. The number is shown on the bar with your Goods, and is red at zero. Below three minutes you get an alarm, which says what is behind it: no kitchen, a kitchen without Grain, food that nobody hauls.
- **As built:** everybody has their own clock, so meals are spread over the five minutes, and at most a quarter of your Workers is away for one at the same time. A Worker walks to the nearest food and then goes on with what it did. A crew near an HQ, a Depot or a Granary gets its meals brought. Elsewhere one of them goes, and the others work on. A post with one place, such as a Watchtower, a Road Gate or an Infirmary, still counts as manned for a minute and a half while its keeper is out for a meal or a Maintenance Kit, and while it starts late after a Storm: the gate stays shut and the tower goes on looking. If the keeper is hurt, dies or is sent elsewhere, that ends at once. In a Storm no crew goes, and while the bell is on nobody does: they'd rather be hungry.
- **As built:** a Worker is hungry a minute after its meal was due. Bread is eaten first, so that Rations are left for the Packs, then Rations and Paste, and raw food last. When no store has a meal, the hungry pick Berries at a Deposit you have found.
- **As built:** a Side that has lost its last Worker gets one newcomer although there is no meal in store, so that somebody can pick Berries or cook again.
- **As built:** an HQ that is closed for its next Tier feeds nobody, like one that burns. Its food still counts, and people wait or go elsewhere.

Fighters eat from their Packs, which they fill at a Granary too. **As built:** they live by that alone, so nobody eats twice. In a tower or another building they eat what is in the Pack, then what is brought. A house where nobody has come home for a while still gets its meals carried in. Some Workers claim they don't know about this.

### Houses

People arrive for free while there is Housing, as in Short Combat. A plain House sleeps four. At Settlement each House can be upgraded once, and you must choose how.

- **You see:** a second floor, or a chimney with smoke. You can read a rival's plan from their roofs.
- **You decide:** *Upper floor:* sleeps eight. More hands for the same ground, and these people need one comfort more than others to be content; *Stove:* still four. It counts as a comfort, and the family stays at home in a Storm, so it needs no place in a Shelter.
- **As built:** the Goods are a bill that haulers bring to the House: 20 Planks for the upper floor, 10 Stone and 5 Metal for the stove. Then it takes 30 seconds. People live on in it meanwhile, and you can call it off and get the Goods back. Every living Faction can upgrade its own homes, but only the Elaran House shows it on its roof so far. The panel says it for all of them.
- **As built:** a House with a stove has four places in a Storm for whoever is near, not only for its own family. If half of your Houses have a stove, that is one comfort for everybody. If half of them have an upper floor, everybody expects one more.
- **Goes wrong:** a colony of upper floors looks wonderful for twenty minutes. Then comes the Capital, which expects two comforts, and yours expects three.

### Comforts and habits

Comforts are Bread, Clothes, Brandy, Fizz, Jewels, and Goods of other Factions such as Honey. They are carried to a [Commons](#commons), and people near it use them up.

- **You see:** the shelf in the Commons, one row for each kind. An empty row is worse than no row.
- **You decide:** when to begin. If your people have had a comfort for two whole Weather cycles, it becomes a **habit**. Until then you can stop it, and nobody will mind. After that, they expect it, for the rest of the match unless some leave for want of it, and each missing habit costs one step of morale.
- **As built:** one Bread or Fizz does for two people for a cycle, one Clothes, Brandy or Honey for four and one Jewels for eight. The more people live near, the faster the shelf goes. Homes within 15 metres of a Commons use it, and a comfort counts for your Side while it reaches half of all your people.
- **As built:** Brandy, Fizz, Jewels and Honey are luxuries. If people have had only one of them for a cycle, it counts half from then on, so change it now and then. Fizz left over after a Storm has gone flat. Fizz needs Gas, so nobody makes it in the Forest World.
- **As built:** a row that ran out costs a step like a missing habit, even if it was no habit yet. Take the row off the shelf and nobody minds, as long as it is none.
- **As built:** nobody has comforts on a long shift, or while they rest after one. A whole cycle of nothing but Paste takes one comfort away, unless there is a luxury.
- **Goes wrong:** you win a crate of Fizz at an event and share it out for two cycles, because why not. Now you are a Side that needs Fizz. The only one who makes Fizz has noticed.

### Morale

One word for the whole Side, not a percentage: **Proud**, **Steady**, **Grumbling** or **Walkout**. A click shows the list of what moves it, in words. Comforts start at Settlement, where they are only wished for. A Town expects one and a Capital two.

| Step | How you get there | What it does |
| --- | --- | --- |
| Proud | One comfort *more* than your Tier expects, everyone fed and sheltered | People arrive twice as fast. Crews keep working in the Omen until the last ten seconds |
| Steady | All that your Tier expects | Nothing. That is what normal is |
| Grumbling | One thing is missing | Nobody new arrives. Crews start late after each Storm |
| Walkout | Two things are missing for a full cycle | One in five leaves work, stands at the HQ and names **one** wish |

- **You see:** how people stand. Proud people talk on corners. Grumbling ones look at the HQ while they walk past it.
- **You decide:** in a Walkout, whether to pay. Their wish is small and exact: *20 Bread, here, before the Omen.* If you deliver, they go back, and you are Grumbling. If you wait, they pack. Each leaver becomes a free arrival at a living rival who is Proud, if there is one with a bed.
- **As built:** the word stands on the bar with your Goods. The mood follows at once, except for a Walkout, which needs a whole cycle at its worst. "Hungry" is one in ten of your people. Late crews start 30 seconds after the Storm. One in four of your own people shows the mood over their head: a star while they are Proud, a small rain cloud while they are Grumbling. Rivals don't see it.
- **As built:** a colony with fewer Workers than a match begins with gets new ones at the usual speed, however low its mood is. Otherwise a raid that kills nearly everybody in a Town would be the end: nobody left to stock the shelf, so nobody would ever come. For the same reason the last Worker never walks out.
- **As built:** a Settlement expects nothing yet, so one comfort there makes people Proud. A Town with all that it expects is Steady.
- **As built:** a wish is a Good you have enough of or can make at your Tier: first a habit they miss, then another comfort, then food. You answer in the panel, and haulers bring it to your HQ like a bill. They wait six minutes, take no orders, and after a minute they go on to the Commons. If the HQ is closed for its next Tier, it takes nothing until it opens.
- **As built:** who leaves goes to the rival with the most room of those who are Proud, never to an ally, and arrives there as one of that Faction's own Workers. That rival is told from whom they came. You are only told how many found a new home. With no such rival they are gone. One missing habit goes with them, the one they asked for if it was one: the others don't expect it any more, so two habits you can't make cost you people once each, not for ever.
- **As built:** in the Omen Proud people go on working only if there is room inside for everybody, as nobody wants to be late for the last place.
- **Goes wrong:** losses in war. Every five Units killed or left outside in one cycle cost a step. People don't hate war. They hate the list on the door of the HQ.

### Those who don't eat

More than a dozen Factions have nobody who eats. They don't get a free match. They get another bill, with the same four steps under other names. (As built, a Clanker Side goes from Version 1.0 to 4.0 with a cap of 15, 30, 45 and 60 Units. It needs charge and dry places first, then a Storm with nobody outside, then Maintenance, and for Version 4.0 nobody Grumbling.) Here are four of them. The rest are in the Faction economies [1](faction-economies-1.md), [2](faction-economies-2.md), [3](faction-economies-3.md) and [4](faction-economies-4.md).

| Faction | Instead of food | Instead of a bed | Instead of comforts |
| --- | --- | --- | --- |
| Clankers | Charge | A dry place to park | One Maintenance Kit per Robot and cycle, from Settlement (their Version 2.0) |
| Unresting | A name on a Headstone, so that somebody remembers them | Nothing | Candles at roll call |
| Pyrekin | Something that burns, all the time | A hearth to come home to | A Good they haven't burned before |
| Tempestari | A cloud overhead for part of every cycle | Nothing. They like the rain | A second cloud, for company |

- **You see:** for the Clankers, the four steps are **Tuned**, **Fair**, **Worn** and **Seized**. Worn Robots squeak, and you can hear it with the camera close.
- **You decide:** whether to repair at all. A Worn Robot works at three quarters of its speed. Kits for forty Robots are forty Kits that could have been Engines.
- **Goes wrong:** Robots don't walk out. One in five simply stops, in the middle of the road.
- **As built:** a Kit lasts a Robot ten minutes, and two more are left to fetch the next. Too few pads or dry places cost a step each. Missing Kits cost one step, and one more for each whole cycle without them. After a cycle at the lowest step one in five stops, those without a Kit first. They stand until the Side is off that step and then go on by themselves. The last one who can work never stops, and if others are lost some go on sooner, so it stays at one in five. You can't order them, but the rain does them no more harm.
- **As built:** a Munitions Factory makes Kits, two from 2 Metal and 1 Crystal. Parts would come one Tier too late for a need that starts at Settlement.
- **As built:** Tuned Robots work and drive a tenth faster, and after the bell they work on until the last ten seconds. Robots don't grieve: losses cost them nothing.

A Clanker Side doesn't have to feed anyone, so it can sell all its Bread. It should. The people who eat it are the ones with an army.

### In the Storm

![Rain, lightning in a Pylon, and the last people running to a Shelter with a lit door](art/long-combined/storm_shelter.webp)

The Storm asks one question: **where is everyone?** What it does to those outside is in [Environments](environments.md#hazards). This is how you answer.

- **You see:** two numbers in the Omen, big and in the middle: *places inside* and *people outside*. They are the only thing on the screen that matters for ninety seconds.
- **You decide:** when to ring the bell. Everyone not in a crew then walks to the nearest free place: a Shelter, a House with a stove, or the HQ. A crew may stay in its building, safe, with its hands in its lap. Ring at the start of the Omen, and you lose a minute of work. Ring at the end, and the woodcutters are still in the woods.
- **As built:** the board at the top of the screen shows the free places inside and the people outside, both in big numbers, and who is farthest away when places are too few. Those nearest to a free place get it. A place is kept for whoever is on the way. An Order goes before the bell: somebody inside who gets one comes out and does it. The same goes for who is badly hurt and would run inside by itself. A right-click on a Shelter or the HQ sends the picked people in without the bell. The HQ has eight places at every Tier, besides anyone who retrains there. When nobody rings, whoever the Storm has brought under half of their HP runs for a free place without being told, and goes back to work after it.
- **Goes wrong:** forty people and thirty places. The game doesn't choose for you. It shows who is farthest away, and you can call a rival's Shelter with one Order: *may ten of mine come in?* They have the rest of the Omen to say yes, no, or how much. Many alliances start at such a door.
- **As built:** you ask on the same small card that trade uses, during the Omen only, and you may offer Goods for the places. The answer is yes or no within a minute; for fewer places the other makes an offer of its own. From the yes on the places are kept, and once the Storm began they can't be taken back. Places and the Goods for them are one deal: until the Storm either of you can call off both, unless the Goods are there already, and then the host can't. From the Storm on nobody can, and the Goods are still owed when it is over. The nearest of your people go there when you ring *your* bell. The hurt among them don't stay for a bed there, unless you are allies. Nobody can attack them inside, nor for a minute and a half on the way home. They leave at the all-clear, or when their host loses the building. If fire or damage drives them out before that, they are left in peace for as long as the agreement lasts and the minute and a half after it. That never covers more people than places were agreed: when others come out after them, those who left first are fair game again. You can also select that Shelter and call them out, one by one or all at once.

In the Storm, all Carts without cover stand still. Buildings go on until their trays are empty. So a Storm is also an exam about what you put in the trays, and it is the best time to look at the flow view and repair your plan.

## Buildings

The shared buildings that don't make a Good. Each Faction may give them another shape and name. Costs show proportions. "Raided" says what happens when the building is lost or robbed.

### Depot

![An open timber store with one shelf for each kind of Good, a crane and a ramp](art/long-combined/depot.webp)

A roof, a floor and a person with a list. It is the most common building in your colony and the first thing raiders look for.

- **Does:** stores 200 Goods of any kind (an HQ stores 800), sends out up to eight haulers, and is the end of every line. Fighters fill their Packs here.
- **Costs:** 15 Planks, 10 Stone. It may be placed anywhere you can see, in enemy country too.
- **Choice:** many small stores or few full ones. A Depot can't burn what isn't in it. A colony with six half-empty Depots is robbed often and never badly.
- **Raided:** half of what was inside lies around it as crates for two minutes. You can save some. So can they.

### Cart Yard

A muddy yard with wheels against the wall, where a carpenter says that it will take until evening.

- **Does:** builds Carts, repairs broken ones, and decides who gets them. All Carts without a line wait here.
- **Costs:** 20 Planks, 10 Stone, 4 Tools. Each Cart costs 8 Planks and 1 Tools.
- **Choice:** a Cart is also a Worker who pulls it. Ten Carts are ten people who don't do anything else. Fill six before you build a seventh.
- **Raided:** Carts on the road go on, but none is replaced, and each breakdown is for good. You notice after ten minutes, as with all quiet disasters.

### Road Gate

A beam across the road, a hut, and a person who wants to know where you are going.

- **Does:** closes a road for everybody but you and those you let in. Enemies must break it or walk around. It also sets the **right of way** for the next crossing.
- **Costs:** 10 Planks, 5 Stone. One Worker inside.
- **Choice:** closed gates slow your own Carts too, by a few seconds each. Behind a gate at the front you sleep well. With a gate at each corner you have built the jam yourself.
- **Raided:** the beam lies on the road and blocks it until somebody clears it away. A clever attacker breaks the gate *behind* your army.
- **As built:** a gate stands over a straight road and is shut only while somebody is in it or just out for a meal; the Clankers' gates mind themselves. It stops enemies and nobody else: allies and whoever is neutral always get through, so it can't lock them in. Your own Carts wait three seconds for the beam and never lose their way because of it. You can leave it open with a click. Whoever is told to go past a shut gate walks up to it and waits; on Attack-move they break it. A broken beam takes the road under it along: no Cart gets through until your Workers have laid that cell again, which they plan by themselves. The right of way at a crossing is set with the signs on the road, as everywhere.

### Accumulator

Tall jars in a shed. They hum, and one is always a little louder.

- **Does:** stores power when there is too much and gives it back when there isn't enough. One keeps a small Town on for two minutes.
- **Costs:** 10 Metal, 5 Crystal, 10 Bricks. The Clankers have their own, without Bricks, from the start.
- **Choice:** *Near the Generators:* it helps everyone a little; *At the end of the line:* it keeps one island alive when the line is cut. The Infirmary would like the second one.
- **Raided:** a full one goes up with a blue flash that hurts everything within two cells, raiders too. An empty one only falls over. You can guess who tells their fighters which it is.

### Charging Station

![A Robot stands on a charging pad with a cable in its back, and the next one waits outside](art/long-combined/charging_station.webp)

A roof, two pads and a cable. For a Clanker it is lunch, bed and a place to meet people.

- **Does:** charges two Robots at a time, in about thirty seconds each. Those who wait stand beside it, off the road, the longest waiting first. The roof keeps four more dry. With Maintenance Kits in its tray it repairs them as well.
- **Costs:** 10 Metal, 5 Stone and a place on the network.
- **Choice:** the queue. If you put it at the centre, then forty Robots arrive in the same minute, and so does your whole traffic. Three small ones at the edges cost more Pylons and never have a line.
- **Raided:** nothing happens for five minutes. Then all Robots who counted on it stop, one after the other, each a little farther away.

### Granary

![A thatched store on stone feet, with sacks, steps and a cat](art/long-combined/granary.webp)

A store on stone feet, so that mice can't get in. The cat is for the mice who haven't heard about that.

- **Does:** holds 300 food, and only food. Everyone within its circle eats from it without a hauler. Berries and Meat in it don't go bad when a Storm ends.
- **Costs:** 20 Planks, 10 Stone.
- **As built:** it takes no hauler to eat there, but one brings the food: what the Depot has beyond what it keeps, and what the kitchens make. Factions that don't eat can't build it. Nothing goes bad yet.
- **Choice:** *Near the Houses:* short walks, and everything is in one place; *Near the farms:* the harvest is safe quickly, and your people walk for each meal. Two Granaries solve it, and then you have two to guard.
- **Raided:** the worst loss in the match. Thieves can take only four each, so they usually burn it. Your counter jumps from fourteen minutes to two, and everybody sees the smoke. Expect offers of Bread, at new prices.

### Shelter

![A half-buried vault with a heavy door, sandbags and a bell](art/long-combined/shelter.webp)

A stone vault under grass, with benches. It smells of wet coats. It is the most popular place in the world for exactly two and a half minutes at a time.

- **Does:** keeps twelve Units safe in every Storm on every world. In a cold one it burns 1 Coal for each minute, or it is only half as good.
- **Costs:** 30 Stone, 10 Planks. Later 20 Bricks make it bigger, for twenty.
- **Choice:** *Where people live:* the whole Town arrives in time; *Where people work:* the miners stay out twenty seconds longer each cycle, and that is a lot of Ore. If there is a Glade far out, a Shelter beside it is worth more than a road.
- **Raided:** people inside Evacuate, into the Storm if it is still on. For most Factions this is a crime, and everyone's Minimap shows who did it. It still happens. In Calm, a lost Shelter is only twelve missing places, and seven minutes to do something about it.
- **As built:** a Shelter costs 30 Stone and 10 Planks. For 20 Bricks it is Bigger, with 20 places, and it stays open while it is built up; this needs no Tier. Everybody hears who drove people out, and the Minimap marks the place for a while.

### Commons

A room with long tables, a stove and somebody who plays the same song. It is where a colony finds out how it is doing.

- **Does:** has a shelf for up to five kinds of comfort. Everyone who lives in its circle uses them. In a Walkout, this is where the people stand after they have been to the HQ.
- **Costs:** 20 Bricks, 10 Glass, 10 Planks.
- **Choice:** what to put on the shelf, and *for whom to see*. The kinds on it are public. Three full rows make your people Proud and your rivals think. You can lock the door and hide the shelf, but comforts behind a locked door don't count for [Prosperity](#prosperity).
- **As built:** the shelf is the building's In-tray, so *Lean* and *Hoard* say how much lies there to be robbed. Whoever sees an open Commons sees its rows and what is in them. Behind a locked door a rival sees only that it is locked.
- **Raided:** all the habits are missing at once. One raid on a Commons with four kinds can take a Capital from Proud to Walkout in ten minutes, without one person being hurt.

### Infirmary

Eight beds, one nurse, and a smell that you remember.

- **Does:** those hurt by a Storm or a fight rest here in half the time, and with one Medicine they are up at once. Clankers have a Service Bay instead, and call it the same thing when they feel sentimental.
- **Costs:** 15 Bricks, 10 Glass, 5 Medicine.
- **Choice:** who gets the Medicine. *Fighters first:* back to the wall within the same battle; *Workers first:* the harvest comes in. The switch is one click, and in a bad hour you will press it four times.
- **Raided:** Medicine is light and worth a lot, so thieves know this door. The patients Evacuate on foot, slowly, and are the easiest hostages in the game. Nobody has built a rule for that, and nobody should.
- **As built:** a fight hurts whoever is left with two fifths of their HP or less, and a Storm whoever it catches outside. The hurt walk at half speed and do no work. They go to the bed where they are well soonest: at home, in the HQ, which has room for all, or here. At home it takes a minute. Whoever finds no bed rests where they stand, for twice as long. A place in a crew is free at once, and they get it back if nobody has taken it. Half the time needs a nurse in the building. The Service Bay needs power instead of a nurse, and 2 Metal instead of a Medicine; it costs 15 Metal and 5 Glass.

### Market Post

![A stall with scales and a striped roof, an office, a price board and two flags](art/long-combined/market_post.webp)

A counter with scales, and a flag for each guest. Without it you can still give Goods away. You just can't get anything for them.

- **Does:** Traders stop here, and other Sides can send offers. An offer is simple: *30 Coal for 40 Bread, five times.* Both sides see the Carts on the way. Credits pay for what doesn't match.
- **Costs:** 20 Planks, 10 Stone, 5 Glass.
- **Choice:** *Inside your walls:* safe, and every guest's driver sees your whole Town on the way in; *At the edge of the Map:* Traders find it first, and so do robbers. The road to it is always the busiest and the least yours.
- **Raided:** open deals stop. Goods on the counter belong to two Sides, and both will be angry with whoever did it. That is its real wall.
- **As built:** it opens at Settlement, and one Market Post for the two of you is enough. The one who owns it puts its part on the counter first, the Carts of the other bring theirs over a real road, and both change hands at once, round by round. If both have a Post, the one who made the offer drives. Each round is one Good for one Good. A gift goes straight to the nearest Depot. The price board, Traders and Credits come later.
- **As built:** the card says who bears a loss on the way *before* you say yes: whoever sends the Goods sends them again, or whoever was to get them goes without. A deal that can't be kept is called off with the reason, and everybody's Goods go home. A partner who robs your Cart or your counter has broken the deal, and the game remembers it for thirty minutes. When a third Side robs the Post, both of you remember. You can mute a Side, and call off any deal. An offer that nobody answered comes up in the list of alarms before its minute is over. A Spectator reads all offers and deals of every Side. Nobody attacks a Cart on a deal, and the partner's Road Gates open for it.
- **As built:** a Bot says yes when it gets a tenth more than it gives, by what the Goods are worth to it, and never to a Side that robbed it lately. It gives places it doesn't need away for nothing. The only offer it makes itself is to share an answer in a Glade, to a Side whose Camp is ahead of its own.

### Watchtower

![A tall timber tower with a lookout, a lamp and a ladder](art/long-combined/watchtower.webp)

A ladder with a view. The person on top has seen everything, and is bored of most of it.

- **Does:** sees twice as far as any other building, and onto High ground of the next level. When an enemy comes into sight it rings, and marks which way they go. With the lamp on, it sees through Dust and at night, and everybody sees *it*.
- **Costs:** 15 Planks, 5 Stone, and one Worker who does nothing else.
- **Choice:** at the edge it gives you a minute to react, and falls first. At home it lives longer and tells you what you already know. Many players build it at the *middle* of their longest road, and they are right.
- **Raided:** you lose a cheap tower and a person, and you know exactly where they are. A rival who leaves your tower standing and walks around it has a plan. Look at the other side.
- **As built:** it sees 36 m far, and warns of fighters and Heroes, not of Workers. The warning is a notice, the bell and a mark on the Minimap with an arrow for the way they go. It warns once for an attack and is quiet for 20 seconds after it. There is no night, so the lamp has a use only in worlds where something hides the land, like Dust; elsewhere the tower has no switch for it. With the lamp lit, everybody sees the tower from anywhere.

## Victory conditions

The Host turns each one on or off. All of them follow three rules, so that nobody wins alone in a corner:

- **Public:** as soon as a Side is a Capital, everybody sees its progress in every condition, in one small table.
- **A last stretch:** nobody wins by surprise. Every peaceful win ends with ten minutes, about one Weather cycle, in which all others know it, know the place, and can still stop it. A bell rings at its start.
- **One lever for each rival:** each condition can be stopped with an army, and also with Goods, trade or cleverness. A Side with six Guards must never be only a spectator.

In 2v2, partners share the win and add up their progress. Only one of them builds the Wonder.

### Conquest

The last Team that has an HQ. It is the oldest plan and the most expensive one, because all the others only have to live ten minutes longer.

- **Win by:** destroying every rival HQ, the second ones too. A supplied HQ mends itself, so cut the roads first, wait for one Storm, and then knock.
- **Everyone sees:** the size of each army, as one of five words from *Watch* to *Host*. Also the road you are building in their direction.
- **How rivals stop it:** by feeding the victim. An attacked Side can take Goods and Shelter from others, and one Cart of Bricks can be worth ten Guards. They can also hit your colony, which has no people at home. And whoever attacks early gives two others an hour of peace.
- **Suits:** the Gorrakai, the Unresting and the Snaggletooths. Clankers with a long Pylon line. Anyone in a 1v1 who is behind in everything else.

### Nexus

![A ring of stone and copper as tall as twelve people, with a floating crystal inside, ten Cores set and two places still empty](art/long-combined/nexus_wonder.webp)

A machine that opens a door to somewhere better. Nobody has asked why the last people who built one aren't here.

- **Win by:** building the Nexus, setting twelve Nexus Cores into its ring and then holding it for ten minutes. During that time it drinks 10 Mana a minute, and all the power it can get. It must stand on open ground, at least 20 cells from any HQ, so your walls don't help.
- **Everyone sees:** the place, from the first stone. A bell at four, eight and twelve Cores. In the last ten minutes, a pillar of light and one clock for everybody.
- **How rivals stop it:** by stopping the clock. It stands still while the Mana tray is empty or the power is off. It starts again from zero if a Core is taken out, which one Unit can do in twenty seconds and carry home in a slow, heavy, glowing way. A stolen Core fits in the thief's own Nexus. Without an army: buy the Crystal, or refuse to sell the last two Instruments.
- **Suits:** the Clankers, the Cogwick, the Underkarn and everyone with an industry they are a bit too proud of.

### Prosperity

You don't defeat anyone. You are just visibly happier than they are, for half an hour. It is a very cruel way to win.

- **Win by:** a Capital with at least three quarters of its Unit cap filled, and Proud at the end of three Storms in a row. The third cycle is the last stretch. Your people compare, and that is called **envy**: you count as Proud only while the open Commons of no rival shows as many kinds of comfort as yours.
- **Everyone sees:** lanterns over your Capital, one after each Storm, and the shelf of every open Commons.
- **How rivals stop it:** by being as well off as you. Any Side can fill a Commons, also those who don't eat. The Clankers can't taste Brandy, but they can put it on display. So the cheapest attack on a happy city is a shopping trip, and the city must then find one kind *more*. The rough way is to burn the Granary, or to make it lose five people in one cycle.
- **Suits:** the Larderfolk, the Elarans, the Nine Courts and the Combhold, who have a comfort of their own that no one else can make.

For those who don't eat, Proud is their own best step, such as Tuned for Robots. Envy is the same for everyone.

### Renown

The whole Map likes you, in public, and in writing. It is won by helping others, and you'd better do it where people can see.

- **Win by:** reaching 12 Renown, and then keeping 12 or more, and the lead, for one full Weather cycle. Renown comes from [Map events](map-events.md) and from the flags of neutral peoples, 3 for each flag. The most devoted Side seldom has more than two flags.
- **Everyone sees:** the number, and which flag flies where. In the last stretch the peoples who like you light a fire each night.
- **How rivals stop it:** by being nicer. A richer gift takes a flag, and that is 3 Renown gone. By winning the next event, or by making sure that you are seen doing something bad. Or they simply attack you: if you hit back at the wrong place, it costs you Renown. The peoples themselves can be attacked, too, at a terrible price for the attacker.
- **As built:** the full cycle is the next one that begins while you have 12 and the lead. Lose either for a moment and you start again. A tie is no lead. Everyone is told when a Side begins its cycle and when it loses it. In Match setup the Host picks whether Renown can win, whether peoples only live there, or whether there are none. The fires burn by the flags of all peoples who like you a little, by day too, since a match has no night.
- **Suits:** the Fablefolk, the Gilded Mire, the Windhoof, and any small Side with good manners. It needs the smallest colony of all, so it is the best way back for a player who is behind.

### Discovery

You finish the last research, and a very large machine answers a question that nobody else had asked. [Research](research.md#discovery) has all of it. Here is only how it fits with the others.

- **Win by:** building the Great Instrument, bringing it three Proofs from three dangerous places, and keeping it alive for the Long Night, which is one full Weather cycle.
- **Everyone sees:** the machine from the first stone, a beam of light over every Proof, and in the end every shadow on the Map, pointing at you.
- **How rivals stop it:** by breaking the tent during a Proof, which takes two minutes, or by cutting the crew or power of the machine for one minute. Without an army: hold back the Nexus Core it needs, or be in the way at the highest hill.
- **Suits:** the Athenaeum, the Echoveil, the Somnari. A Side that has good study buildings and one or two Units it is ready to risk.

### The time limit

The Host may set a limit, from 60 to 150 minutes. At the end there is a **score**, and a match without a winner gets one.

- **Win by:** points for progress in every condition that is on, from 0 to 100 each. Only your **best two** count. So it pays to be good at something, and it never pays to be a little of everything. For Conquest, points come from HQs that you helped to destroy, and from your own that still stand.
- **Everyone sees:** the full table, until ten minutes before the end. Then the table goes dark, and it stays dark. Everybody remembers who was ahead, and nobody is sure any more.
- **How rivals stop it:** with the last ten minutes. The leader is known, two others have time for one operation, and it isn't clear if it is enough. If two Sides have the same score, the one with fewer Units lost wins.
- **Suits:** a school night. Also Bots, who can count.

If there is no limit, the weather sets one. After minute 120, each Storm is a full step stronger than the last, whatever the world's own limit says. By minute 150 nobody has a roof, and somebody has won.

## Bots, saving and pacing

Two hours is a long time for a computer to look clever, and for a person not to need the toilet. This group deals with both.

### A Bot with a plan

Short Combat Bots react. A Bot in this mode must want something for an hour. It has three parts, and each is allowed to be wrong.

- **How it works:** the **Planner** picks one Victory condition, from its Faction, the world and what the others do. It thinks again at each new Tier and in every third Calm, not every second. The **Quartermaster** builds from tested pieces, such as *Depot with Sawmill and four Houses*, and reads the same "why has it stopped" chain as you. The **Marshal** has a budget: so many Units, so many minutes, and a target from the raid table.
- **What you notice:** a Bot gives itself away. One that wants the Nexus buys Crystal at minute thirty. One that wants Prosperity asks for your Bread. It keeps a small list of who robbed it and who paid on time, and it won't trade with a thief for three cycles.
- **What can go wrong:** a perfect Bot that never has a jam is no fun, and one that starves in the fourth Storm isn't either. **Easy** Bots solve one problem a minute, **Hard** ones six. They get no extra Goods, and see no more than you.
- **As built:** so far the levels are about [Glades](glades.md), [Map events](map-events.md) and neutral peoples only. An Easy Bot goes to quiet Glades and to few events, and takes its time. A Normal one dares Perilous Glades and courts one people. A Hard one dares Forbidden Glades, courts two and goes for a victory by Renown. All of them bring Relics home and use them: one that works alone goes where a crew is missing, and one that stops time holds up a stronger attack on the HQ or the clock of a Glade. On an emptied Glade they build what pays and fetch what it makes. In the base all three play alike.

### Pause and speed in Solo

In a Solo match, time belongs to you.

- **How it works:** pause at any moment, and give Orders while the world stands still. Speeds are half, normal, double and four times. Half is for fights. Four times is for the last minute before a Storm that you are ready for, and you will feel very good about it.
- **What you notice:** the game goes back to normal speed by itself when something happens that you have ticked in a list: *enemy in sight*, *Omen*, *food under five minutes*, *a rival's bell*. New players start with all of them on.
- **What can go wrong:** playing the whole match in pause. That is allowed. It takes four hours, and some people call that a good Sunday. A Replay plays Orders at their tick, so it never shows how long you thought about them.

### Two hours on a LAN

Nobody has two free hours. Four people have it even less.

- **How it works:** a long match has **chapters** of three Weather cycles, thirty minutes. In the quiet minute after every third Storm the game offers a break. If all agree, it saves and stops. Outside of that, each player has two pauses of three minutes. It says who paused, so choose the moment with care.
- **What you notice:** the match can go on tomorrow. The Host has the file. Guests take their Seats again, and if somebody can't come, a Bot takes over their Side with the plan it guesses from what is there. The real player can sit down again at the start of any Calm.
- **What can go wrong:** someone is Defeated at minute forty and has to watch the others for an hour. So a Defeated player can be asked to become a **deputy**: they get a chair at another Side and may give Orders to what its player hands them, such as one Depot, the roads or one Command group. Nobody has to accept, and revenge isn't guaranteed. **Cost to build:** low to medium. Two people give Orders to one Side.

The Host can also set **early peace**: no Unit may attack another Side's Units or buildings before the end of the second Storm. It is off unless the Host turns it on.

### Saving

A match this long must survive a power cut, also a real one.

- **How it works:** the game saves by itself at the start of every Omen, and keeps the last three. In Solo you can save whenever you like. On a LAN the Host can.
- **What you notice:** almost nothing. The simulation already makes Keyframes for Replays, and a save is one Keyframe with the Seats and the Event seed. When you load it, you first get a short page: *where you were, what was stuck, what you had just ordered.* After three days, that page is worth more than the save.
- **What can go wrong:** loading again after each mistake. Solo has a switch, **one save only**, for those who don't trust themselves.

### Less to click at minute ninety

A Capital has eighty Units and forty buildings. The number of clicks must not grow with them, or the last half hour is work.

- **How it works:** what you did by hand at Outpost becomes a standing order later. Crews refill by themselves. Lines run until you stop them. **Copy district** puts down a Depot circle with everything in it as Construction sites, for you to change. An alarm list on the side shows at most five things, the worst first.
- **What you notice:** in Outpost you give Orders to people. In Town you give them to Depots. In a Capital you move three numbers and an army.
- **What can go wrong:** too much of it, and the colony plays itself. The rule for each helper: it may repeat your decision, and it may never make one. It will refill a crew. It won't choose which of two buildings gets the last four people.

## Open questions

- **Is one Cart per crossing really fun, or only a trap?** I think it is fun if the flow view is good, so build that view together with the first Cart. If tests say it is a trap, let two Carts through on Paved crossings before touching anything else.
- **Should enemies get the full speed of your roads?** I suggest yes. It makes every road a decision. If raids become too fast, slow down enemies on roads inside a Watchtower's sight, and not everywhere.
- **Is one morale for the whole Side enough?** I suggest yes at first. Morale per Commons would be richer and would make raids sharper, but the player would need a map for it.
- **When may a Hero come?** I suggest at Settlement. At Outpost a Hero is a third of your army and decides the match before there is one.
- **Can envy work in 1v1?** There it is a duel of two shelves, and could last for ever. The time limit or the growing Storms end it. If that feels bad, let envy count only from the second Storm of the three.
- **How many Units can we afford?** Measured: 80 each, for two, three and four Sides, also at four times the speed, as long as everything this mode adds stays within a small budget. See [what a large Long match costs](../../research/large-long-match-cost.md).
