# Glades

A Glade is a hidden place on the Map. Something grows, stands or lies around it, so nobody can see in. A Side opens it, finds out what is there, and has to answer it.

The most important idea: **a Glade is a question, not a chest.** You open it, and it asks you something with two to four possible answers. Each answer costs something different and gives something different, and you only get to give one. A good Glade is one where two players at the same table would argue about the right answer.

Three rules hold everywhere:

1. **Signs never lie.** You always know how dangerous a Glade is before you touch it.
2. **Nothing is rolled when you click.** The Event seed decides the contents before the match starts, so knowing the Map gives nothing away. The panel shows every cost, time and result. Surprise comes from what is inside, never from bad luck.
3. **Every danger has several ways out.** You can pay with Goods, with a crew and time, with force, or by being clever. No Side is stuck because it lacks one Good or has no army.

## How Glades work

What a player sees, clicks and risks, from the first glimpse to the last crate. The numbers are in `long_combined_glades.tres` and `short_economy_glades.tres`.

Built so far: how a Glade works in both modes, the Covers Thicket, Rockfall, Salt crust and Old wall, all seven Quiet Glades ([ADR 0041](../../adr/0041-a-glade-is-data-in-five-parts.md)), and all nine Perilous Glades with their creatures and clocks ([ADR 0043](../../adr/0043-a-creature-has-one-goal-and-a-clock-ends-in-effects.md)), and all seven Forbidden Glades with the four Ruins and four Relics ([ADR 0045](../../adr/0045-a-relic-and-a-ruin-are-data-made-of-powers.md)). About half of the Quiet and Perilous Glades are put together from parts, with Twists ([Combining contents](#combining-contents)), and the Clankers and Blackquill have Choices of their own ([Glades and Factions](#glades-and-factions)).

### The Cover

![Two Workers cut a lane into a dark Glade while something inside looks back](art/glades/glade_edge.webp)

The Cover is a closed ring of cells around an open space. In Long Combined a Glade is 14 cells across and its ring three thick, in Short Economy ten and two. A larger one leaves too little of the Map for everything else, so a small Map has fewer Glades, and the ground they cover stays below a quarter. It is an Obstacle that Workers can remove one cell at a time. No sight gets in, not even from High ground. What the Cover is made of depends on the world.

- **Rule:** cutting a cell takes a Worker a few seconds and often gives a little of a Good. The Glade opens when the first cell of the inside can be reached on foot. Up to three Workers fit at one lane. There is always a way round a closed Glade: no Cover ever stands across the last way between two HQs, and nobody can build or lay a road in one except a Camp.
- **You decide:** *where* to cut. A lane one cell wide is fast, and easy to hold. Three cells wide is slow, but a road and Carts fit through it. A lane on the far side can't be seen from your rival's base, and can't be seen from yours either.
- **Rivals can:** use your lane. The Cover doesn't care who cut it.

| Cover | Where | How it opens | What makes it different |
| --- | --- | --- | --- |
| Thicket | Woods | Workers fell it, and every cell gives Wood | Fire opens all of it in one minute, and burns half of what is inside |
| Rockfall | Hills, Mineral Planet | Workers dig it, slowly, for Stone. Ten Ammo blows a lane at once | The blast is heard by every Side |
| Blue ice | Cold worlds | Coal melts a lane in seconds. Picks are slow and give Ice | It freezes shut in the next Storm, with whoever is inside. A burning lantern keeps the lane open |
| Fogbank | Marsh and coast | Set lanterns, one Glass each, every four cells | You never see more than four cells ahead, even after it is open. Take a lantern away and the path is gone |
| Dune | Deserts | Dig, and shore up the lane with Planks | Each Storm moves the dune. Some Glades open by themselves, others close |
| Salt crust | Dry seas, Mineral Planet | Walk over it. There is nothing to cut | People cross it and it still hides what is inside. A Cart would fall through, so no road lies on it, and whatever a Choice costs or gives is carried by hand |
| Old wall | Ruins, any world | One Tools opens the only gate, on the side that looks to the middle of the Map. Or Workers take a part of it down, very slowly, for Stone | Anybody can shut the gate again, and who doesn't see that finds out by walking there. From inside it opens for nothing. A gate that was taken down with the wall stays open |

### Signs

The edge of a Glade tells you two things. The first is free. The second costs time.

- **Rule:** old standing stones show the danger: one for Quiet, two for Perilous, three for Forbidden. Everybody who has been at the edge knows them, and they stand on all four sides. A Worker who **listens** at the edge for 30 seconds gets the second sign, which hints at the contents. Five Instruments name the contents exactly.
- **You decide:** open now, or listen first and let a rival see your Worker standing there.
- **Rivals can:** listen as well. A sign belongs to the place, not to who found it.

Signs come from what is inside, so players learn to read them:

| Sign | It means |
| --- | --- |
| Smoke | Somebody lives there |
| A steady hum | A machine is still running |
| Thin rings of light over the trees | Something that watches the sky |
| Deep wheel tracks that go in and don't come out | A wagon is stuck |
| The smell of berries | Fruit |
| A road under the grass | A way through |
| Warm ground, no snow | A hot spring |
| No birds, and a smell of hot metal | A furnace for giants |
| Birds in a circle | Something died, or many things did |
| Birdsong that stops when you come close | Something alive and large |
| No birds at all | Three stones, always |

### Waking a Glade

- **Rule:** opening a Glade wakes it. A **Quiet** Glade does nothing. A **Perilous** Glade starts a clock of three to five minutes, and the panel says what happens at the end. It is about whoever lives nearest. Its creatures do one thing each, and their tooltip says what. A **Forbidden** Glade changes something on the Map at once, starts a longer clock, and tells every Side that it is open.
- **You decide:** when to open. Before a Storm, you have no time. After a Storm, everyone else is also free to come. Most Glades can stay closed forever, and that is a real choice.
- **Rivals can:** open a Perilous Glade next to your base and walk home. The clock doesn't care who opened it, only who lives nearby. To keep this fair, getting into a Perilous Glade takes at least two minutes in plain sight, by whatever way: more Workers don't make it shorter, and fire and blast wait as well.

### Camp and crew

- **Rule:** a crew of up to six walks in and pitches a **Camp**, for five Planks. The card of the Glade shows the Choices to everyone who has seen inside, and the Camp is told there which one it works for. Goods for a Choice must be hauled there by crew or by Cart. Then the crew works, and a bar fills. When it is full, the other Choices are gone.
- **You decide:** who goes. Six people in a Glade are six people not at the Bakery. They eat the Rations they brought. A bigger crew works faster until four, and after that only carries more.
- **Rivals can:** raid the Carts on the way. In Long Combined, that is often easier than raiding the Glade.

A crew that fails gets **hurt**, not killed: it walks home slowly and rests, as after a fight in [Long Combined](long-combined.md#infirmary). Medicine puts it on its feet at once. Choices that hurt somebody say so before you click. Robots go to a Service Bay instead, and need Metal.

### Several Sides in one Glade

- **Rule:** every Side may pitch its own Camp, and everyone in the Glade sees every Camp's bar and Choice. The first bar to fill wins. The others keep whatever Goods they haven't used.
- **You decide:** race, fight, or make a deal. Two Sides may pick the **same** Choice and **share** it: each pays half and gets half, and both crews fill one bar. One click offers it, one click on the offer card accepts it. What can't be halved, such as a house, can't be shared.
- **Rivals can:** wait until your bar is at 80 percent. A bar whose crew has left doesn't go down for one minute, and any Side can finish it if it brings the missing work. Never leave an almost finished job alone.

### Fair for every Side

- **Rule:** the Map seed places Glades in **matched sets**, and the Event seed gives each Side the same hand of contents. Each Side has the same number of Glades at about the same walking distance from its HQ: first one Perilous, then one Quiet, both within easy reach. The ones between Sides are at equal distance from all of them, and the Forbidden ones are always between Sides. A Map that has no fair room for a set goes without it: better no Glade than an unfair one. What every Map needs comes first: a ground for Map events that is fair for all, one Perilous Glade for each Side, never where an HQ needs its room to build, and one Forbidden Glade where one fits. Both the ground and the Forbidden Glade want the middle, which is about as far from everybody, so the ground is chosen where it leaves the other room. Everything else shares what room is left. Where hills leave no fair room, the HQs move, and if that doesn't help, the hills get wider and the middle stays open. At least 95 Maps in 100 have the Perilous set. A Map for more than two Sides is larger than its settings say: each further Side adds half the ground of a Map for two, so every Side has as much of it as in a duel, and rivals are about as far apart. That is what makes room for a Forbidden Glade and for three peoples. The Host chooses Off, Few, Normal or Many. Off gives the same Map as before there were Glades. The Host also chooses how dangerous they may be: All, No Forbidden or Only Quiet.
- **You decide:** nothing here. This is the generator's job.
- **Rivals can:** guess. Near Glades are drawn from the same small hand of contents, shuffled per Side. If you found the Kettle Spring, your rival has one too, probably unopened. That is worth a visit.

Two more promises. No Choice needs a Good that this Map can't make. Where one of the Factions can't make the Good, the same Choice asks everybody for one that all of them can make. And every Side gets at least one Glade it can answer without fighting.

### Short Economy and Long Combined

The same places, asked in two different ways. In Short Economy nobody can be attacked, so the fight moves to the start: who arrives first, and with what in the cart.

| | Short Economy | Long Combined |
| --- | --- | --- |
| Who goes | One **Survey party** per Side. It can't be attacked | A crew of up to six, with escort if you like |
| Before leaving | Load **one** Choice worth of Goods, bought at today's price | Nothing. Haul what you need later |
| Opening | The first party to arrive opens it, 20 seconds. Then each has 20 seconds to choose, in the order they came | A crew cuts the Cover, one to three minutes |
| Several Sides | First to arrive takes one Choice. The second picks from what is left. The third gets the walk home | First bar to fill, or share |
| Force | Gone. Those Choices don't appear | Allowed, and loud |
| Rewards | Claims, Patents, Credits and prices | Buildings, people, Knowledge, Relics |
| Clocks | They touch the market or the Sides' buildings for a while. Nothing is lost for good. A called Glade has no time of its own: the clock runs out when no party answers | They touch the Map |
| Per match | About one called every two minutes, four to six in all where the Map has room, announced one minute ahead, and never during the Call of a Map event | Two per Side near home where the Map has room, more between Sides |

Loading the cart is the Short Economy moment. You know the sign, not the contents. "Smoke" means people, so you load Rations. Your rival loads Tools. One of you is going to look silly in front of everybody.

## Quiet Glades

One standing stone. Nothing here bites. A Quiet Glade offers three nice things and lets you have one, and that is worse than it sounds. In Short Economy every Choice in this group costs Goods from the cart. The crew's time doesn't count.

### The Warm Stove

![A cottage in the woods with its door open and the stove still warm](art/glades/warm_stove.webp)

A cottage with an open door. The stove is lit, the washing is wet and the breakfast is half eaten. Somebody heard you coming and left, one minute ago.

- **You see first:** a thin line of smoke, straight up.
- **Inside:** the house of Old Pell, a trapper who hates company and knows every Glade in the area.
- **Choices:** *Leave a gift:* 5 Bread, or 5 Rations in a match without Bread, and one crew for 20 seconds, and at the next Calm you get the exact contents of the three nearest closed Glades; *Move in:* 2 crew for 30 seconds, and you have Housing for four and a small food store, but Pell sits on your HQ steps and complains, which costs your people a little mood, until you finish one more home; *Strip it:* 4 crew for 60 seconds for 25 Planks, 10 Bricks and 5 Tools, and no trapper in this match ever talks to you.
- **If ignored:** after one Weather cycle the stove is cold and Pell is gone. Only *Strip it* is left.
- **In Short Economy:** the gift shows you the contents of the next two Glades before anyone else. That tells you what to load. The gift costs 5 Rations or 5 Planks. *Move in* costs 10 Planks or 12 Stone and gives one free Claim. *Strip it* costs 2 Tools and gives 20 Planks and 10 Stone.

### The Stuck Merchant

![A merchant with an umbrella next to a wagon that has sunk to its axles](art/glades/stuck_merchant.webp)

A covered wagon, down to its axles in mud. The merchant has been here for a week, and is writing down who walks past without helping.

- **You see first:** deep wheel tracks that go in and don't come out.
- **Inside:** a Trader with a full wagon and a good memory.
- **Choices:** *Dig out the wagon:* 10 Planks and 4 crew for 90 seconds, and the merchant brings 3 Instruments to your HQ every ten minutes for the rest of the match; *Buy the lot:* 20 Rations and one crew for 20 seconds, and you get 6 Parts, 4 Tools, 6 Glass and 4 Medicine now, with no friendship and no grudge; *Unload the wagon:* 4 crew for 40 seconds for almost the same Goods for free, and the merchant complains on your HQ steps until you finish one more home, and no merchant in this match talks to you again.
- **If ignored:** after one Weather cycle the merchant has walked off with the notebook and everything worth having.
- **In Short Economy:** *Dig out* costs 10 Planks or 12 Stone, and you buy everything a quarter cheaper for three minutes. *Buy the lot* costs 15 Rations. *Unload* costs 1 Tools for the same Goods, and for three minutes you pay a quarter more for everything you buy. Everyone sees who did it.

### The Kettle Spring

![Three steaming pools between walls of ice, with a Worker already in one of them](art/glades/kettle_spring.webp)

Three round pools of hot water, one above the other. Before you have read the panel, one of your Workers is in it.

- **You see first:** warm ground. Snow doesn't stay here.
- **Inside:** endless heat. There is enough for one use.
- **Choices:** *Bathhouse:* 20 Bricks (or 30 Stone), 10 Planks and 3 crew for two minutes, and its baths are a comfort for 20 people that never runs out, as long as your colony is no bigger than that; *Steam pipe:* 10 Metal and 5 Parts (or 20 Stone and 8 Glass) and 3 crew for 90 seconds for a small Generator that needs no fuel and doesn't stop in a Storm; *Bottle it:* 15 Glass and 2 crew for 40 seconds for 20 Medicine without Herbs, and then the spring is dry.
- **If ignored:** nothing. Hot water is patient. But a rival's people like baths too.
- **In Short Economy:** *Bathhouse* costs 12 Planks or 15 Stone, and your people work 15 percent faster for four minutes. *Steam pipe* costs 10 Metal and gives two free Claims. *Bottle it* costs 10 Glass and gives 14 Medicine at once.

### The Quiet Herd

![A huge beast with a garden on its back lowers its head to a Worker with a block of salt](art/glades/quiet_herd.webp)

Five animals the size of houses, standing still. They have been standing for so long that they have moss, mushrooms and two small trees each.

- **You see first:** birdsong that stops when you come close.
- **Inside:** a herd of **Mosshorns**. Gentle, slow and interested in Salt.
- **Choices:** *Lead them home:* 10 Salt, or 20 Grain in a world without Salt, and one crew for a minute, and four Mosshorns walk to your HQ, very slowly. Each one that arrives pulls one of your Carts, with twice the load and nobody needed to push it; *Fence them in:* 15 Planks and 3 crew for 60 seconds, and the Glade is a pen that turns Grain into a lot of Fibre; *Hunt:* 4 crew for 30 seconds for 80 Meat, and the noise starts the clock of the nearest Perilous Glade, opened or not.
- **If ignored:** after one Weather cycle the herd has wandered off.
- **In Short Economy:** *Lead them home* costs 10 Salt or 12 Grain and brings you 20 Fibre three times, and a second Side can have the same. *Fence them in* costs 12 Planks or 15 Stone and brings 10 Fibre every minute, eight times. *Hunt* costs 2 Tools and gives 18 Rations.

### The Star Floor

![A ruined round floor with a map of brass stars and a bent instrument in the middle](art/glades/star_floor.webp)

A round stone floor with a sky of brass and light set into it. The walls are mostly gone. The instrument in the middle is bent, and still turns.

- **You see first:** thin rings of light that turn slowly above the trees.
- **Inside:** an observatory. It knows what the sky will do, if you can read it.
- **Choices:** *Read the floor:* 2 crew for two minutes, and you learn exactly what is inside the two nearest closed Glades. You also get 20 Knowledge. This is the only Choice that leaves the others for everybody; *Mend the instrument:* 5 Instruments (or 12 Glass) and 2 crew for 60 seconds, and you know your next two Storms, in order, for the rest of the match; *Pull up the brass:* 4 crew for 60 seconds for 15 Parts, and nobody ever reads it again.
- **If ignored:** nothing. That is why players forget it, and why somebody else reads it.
- **In Short Economy:** *Read* costs 8 Rations and shows you the next three Glades. *Mend* costs 3 Instruments or 8 Glass, and for five minutes you hear every forecast 40 seconds before the others. It is probably the best Quiet Glade there is, for a player who can wait. *Brass* costs 2 Tools and gives 8 Parts.

### The Orchard in Rows

Fruit bushes in straight lines, planted by somebody and forgotten for a hundred years. The rows are too straight, and they still point at something.

- **You see first:** the smell of berries, half the Map away.
- **Inside:** old Berry bushes in fine health. The rows point at the nearest Perilous Glade.
- **Choices:** *Keep it:* 5 Water and 2 crew for 40 seconds, and it is a building of yours that gives Berries for as long as a crew stays in it, without ever running out; *Take cuttings:* 10 Herbs and one crew for 90 seconds, and every Farm you own gives Berries with each harvest from now on, but the old bushes die; *Harvest and fell:* 4 crew for 60 seconds for 80 Berries and 30 Wood, and that is the end of it.
- **If ignored:** it stays.
- **In Short Economy:** *Keep it* costs 12 Planks and brings 8 Berries every minute for the rest of the match. *Take cuttings* costs 8 Herbs and does the same as above. *Harvest* costs 2 Tools and puts 80 Berries on your shelves in one lump. If two Sides arrive, the second one usually gets the lump, and the price falls for the first.

### The Unfinished Bridge

Two stone piers and a stack of cut blocks. The builders stopped for lunch, long ago. The Glade is worth nothing. The way through it is worth a lot.

- **You see first:** a road under the grass that runs straight into the Cover.
- **Inside:** the missing half of a shortcut, on the line from the Glade to the middle of the Map.
- **Choices:** *Finish it:* 30 Planks, 10 Stone and 4 crew for two minutes, and a paved road leads straight through the Glade, Cover and all, and ten cells on at both ends, for everybody on the Map; *Add a gate:* the same plus 15 Bricks (or 25 Stone), with a Road Gate of yours across it. While one of your people stands in it only your Team gets through, until others break it down; *Take the stones:* 4 crew for 60 seconds for 40 Stone, and there is no way through for the whole match.
- **If ignored:** a shortcut to your base that you didn't build can be built by the other side.
- **In Short Economy:** *Finish it* costs 12 Planks, and your Survey parties go half as fast again to every later Glade. *Add a gate* costs 18 Planks: then all parties do, and a rival's pays you 60 Credits each time, if it can. *Take the stones* costs 1 Tools and gives 25 Stone. It is spite, and spite has a price.

## Perilous Glades

Two standing stones. Opening one starts a clock, and the panel says what happens at the end. Each has four answers in Long Combined, because a player who has no Coal, no time or no army must still have one. In Short Economy each has two to four, and none of them is force.

### The Lamp Mother

![A tall creature with a glowing face comes back to her nest while a Worker carries an egg away](art/glades/stilt_nest.webp)

A nest made of whole trees, and five warm eggs as big as a Worker. The nest is empty because she is out looking for food. She is as tall as an old pine and has a lamp where a face should be.

- **You see first:** tracks. Three toes, one metre long, and they go **out**.
- **Inside:** five eggs, and a clock that is a real creature. She is walking back, and you can see her lamp above the trees. She arrives after three and a half minutes.
- **Choices:** *Keep the eggs warm:* 10 Coal and 2 crew who stay until she is back, and she lets you be, and guards this Glade for you; *Lead her home*, for who has learned Tame Guardians: 12 Meat or Rations and 2 crew until she is back, and she guards one of your buildings from then on, for 6 Meat every five minutes; *Take the eggs:* one Unit per egg, at half speed, for 40 Meat each or one tame **Lampling** per Weather cycle, and she follows the eggs, not the Glade; *Leave one at a rival's gate:* one crew and a long walk, and she looks for it there and is not polite; *Face her:* about ten fighters, slow and expensive, and whoever beats her gets 120 Meat, 20 Crystal and a lamp that lights a large area.
- **If ignored:** she comes home, sees the lane you cut, and stands in it. It is shut for one Weather cycle, for your crew as well. You can cut another one beside her, or beat her.
- **In Short Economy:** two parties can take two eggs each, worth 20 Rations. *Keep the eggs warm* costs 10 Coal or 8 Planks and brings a Claim, and she lets everybody be. Otherwise she follows whoever took eggs last, and one of their buildings stands still for a minute while she looks through the windows.

### The Weaver Overhead

![A huge spider above a wagon and three hanging cocoons, while one Worker cuts and another stands very still](art/glades/weaver_overhead.webp)

A web as wide as a house, a wagon that never arrived, and three cocoons with boots sticking out. The boots move.

- **You see first:** no wind. The leaves at the edge hang quite still.
- **Inside:** the Weaver, asleep. The web tells her about everything that moves. Clock: five minutes, then she is hungry.
- **Choices:** *Cut quietly:* one crew for two minutes frees all three, with 10 Medicine and 15 Cloth from the wagon, but if **any** other Unit moves inside the Glade, she wakes, and it doesn't have to be yours; *Feed her:* 15 Meat or Rations per cocoon, one crew, no risk, and she lets one person go each time; *Smoke her out:* 8 Coal or 12 Wood and 2 crew for 40 seconds, and she leaves for good, but the web burns with one cocoon in it, so two people come home; *Fight her:* about eight fighters, and all three are free, with 30 Cloth out of the web; *Lead her home*, for who has learned Tame Guardians: 10 Meat or Rations and one crew for 45 seconds, and she guards one of your buildings. People hear of everybody you free: 3 Renown for cutting or fighting all three out, 2 after the smoke and 1 for each cocoon she lets go.
- **If ignored:** she spins over your lane, and at the next Storm she moves house. Her new home is the busiest road nearby.
- **In Short Economy:** three answers for three parties. *Cut quietly* frees a person who knows of a free Claim and pays 60 Credits. *Feed her* costs 10 Rations and brings 12 Medicine. *Grab what hangs lowest* is free, for 20 Cloth and 6 Tools, and then she looks through the windows of one of your buildings for a minute.

The three from the cocoons join you as Workers. Later they may be somebody: a Trader, a lost Mage, and one who only wants to go home.

### Nobody Turned It Off

![A roaring boiler with four chimneys makes plates and throws them on a pile](art/glades/nobody_turned_it_off.webp)

An automatic foundry, left running. It fells the Glade around it, burns the trees and makes metal plates for an order from long ago. The needle on the gauge went past red some years back.

- **You see first:** a steady hum, and four lines of smoke.
- **Inside:** a Smelter that needs no crew, and 60 Metal on a pile. Clock: four minutes until the boiler bursts and burns everything within six cells.
- **Choices:** *Shut the valves:* 4 Tools or 12 Metal and 4 crew for 90 seconds, and you own a Smelter here; *Feed it well:* 20 Coal or 30 Wood, 20 Water or Ice and 2 crew for 60 seconds, and it makes 100 extra Metal before it dies in peace, 160 in all; *Break the door:* any fighter for a minute, and it stops at once and leaves only the pile of 60; *Help it burst:* 10 Ammo or 8 Sulphur and one brave crew, who comes out hurt, and the blast takes the pile, but opens a rich Ore Deposit under the floor; *Take the night watchman*, for who has learned Tame Guardians: 4 Tools or 12 Planks and 2 crew for a minute, and the machine that walks its rounds guards one of your buildings, for 3 power all the time.
- **If ignored:** the blast, the fire, and a burnt ring where the Cover was. The Glade is open to all, and the Ore lies there.
- **In Short Economy:** *Feed it* costs 15 Coal or 20 Wood and puts 60 Metal in your Stockpile. *Shut the valves* costs 4 Tools or 12 Planks, and its hands help one of your buildings to work half as fast again for four minutes. *Break the door* is free, for 20 Metal. If nobody answers, the blast makes Metal expensive for two minutes.

### The Penned Storm

![A small thundercloud held between four bent masts, with crystals growing below](art/glades/penned_storm.webp)

Somebody caught a storm and built a fence around it. It has been angry for a long time. Crystals grow where the lightning hits.

- **You see first:** a rumble from a clear sky, every five seconds, exactly.
- **Inside:** a small storm, four masts and good Crystal. Clock: five minutes, then the first mast falls.
- **Choices:** *Ground it:* 12 Metal and 3 crew for 90 seconds for a strong Generator here that never stops; *Run between the strikes:* one Unit at a time for 15 Crystal each run, four runs in all, and whoever is one too many gets hurt; *Let it out:* one crew for 20 seconds, and the Weather cycle jumps to its Storm **now**, for everybody, at half its usual length; *Pull down the masts:* any fighter, from six cells away, and it bursts at once and leaves 60 Crystal, and hits everything in the Glade.
- **If ignored:** it escapes and goes home, which means it drifts to the tallest building nearby and stays there for a minute. What stands beside it waits.
- **In Short Economy:** *Let it out* starts the forecast shock immediately. If you are ready and they are not, that is the whole match. *Ground it* costs 10 Metal or 14 Stone and makes one of your buildings half as fast again for four minutes. *Run between the strikes* is free, for 12 Crystal, and two parties can do it.

### Roll Call

![Seven skeletons stand to attention in front of a bell while a Worker holds a list](art/glades/roll_call.webp)

A small graveyard with a large bell. When the bell rings, the dead get up, stand in rows and wait for somebody to read their names. Nobody has come for some time, and they are too polite to lie down.

- **You see first:** birds in a circle, and one bell stroke at sunset.
- **Inside:** 12 dead soldiers, a bell and a list. Clock: at the first Storm that begins two minutes or more after you opened it, the bell rings. Then only the names, the burial and the bell itself are left, and all 12 walk.
- **Choices:** *Read the names:* one crew for three minutes, no cost, and it must be one Unit from start to end, and they lie down and leave you their Relic: the Honest Bell, the Empty Coat or a Slow Hour, or 4 Instruments and 4 Jewels when all of them were found; *Give them work:* 12 Tools, and six of them work for you like your own until the next Storm begins; *Bury them well:* 15 Stone and 4 crew for 90 seconds, and people hear of it, which is 2 Renown; *Break the bell:* any fighter for 30 seconds, for 30 Metal, and half of them never rise again and the other half are angry about it.
- **If ignored:** they stand in the doorways of the nearest base for a minute after every Storm. They don't fight. Nobody can get past them, and production waits.
- **In Short Economy:** *Give them work* costs 5 Tools or 12 Planks, and one of your buildings gets a night shift: more than half as fast again for four minutes. *Read the names* is free and lifts your Share price for three minutes, because it looks good.

### The Mushroom Choir

![Tall mushrooms with open mouths sing around a sleeping Worker](art/glades/mushroom_choir.webp)

A ring of tall mushrooms, singing. It is a beautiful song in four voices. Everybody who hears the second verse falls asleep.

- **You see first:** a tune. Your Workers at the edge begin to hum it.
- **Inside:** 60 Herbs and some sleeping people who are not yours. Clock: every minute, the song reaches one cell further.
- **Choices:** *Stuff your ears:* 6 Cloth and 3 crew for 60 seconds, and you take the Herbs and the choir keeps singing, but no further than it reaches now; *Wait for rain:* free, but only in the first minute of a Storm, when the mushrooms close their mouths; *Burn it:* 10 Coal or 15 Wood and 2 crew, and it is safe for good and two of the sleepers join you, but everyone within eight cells of the smoke sleeps once more; *Teach them a new song:* 3 Instruments and one crew for two minutes, and they sing to rivals but not to you.
- **If ignored:** each verse puts whoever hears it to sleep for 20 seconds, and reaches one cell further, up to twenty. At some point it reaches the nearest building, and its crew naps. Units without ears don't care. Clankers walk straight in, pick the Herbs, and have no use for them.
- **In Short Economy:** two parties can each take 30 Herbs, if both brought 3 Clothes or 10 Fibre. *Teach them* costs 3 Instruments or 10 Planks and makes one building of the nearest rival sleep for a minute and a half. *Burn it* costs 10 Coal or 15 Wood, and the neighbours pay 150 Credits for their quiet nights.

### The King of Here

![A man with a crown sits on a very high chair behind a gate with three fence posts on each side](art/glades/toll_king.webp)

A gate with a fence of three posts on each side. Behind it, on a high platform, sits a king. His kingdom is this Glade. He has 12 subjects and a long list of laws.

- **You see first:** smoke, and a trumpet played badly.
- **Inside:** King Osbert the Only, 12 people and a store with 60 mixed Goods. Clock: four minutes, then he declares war and closes your lane with a second gate.
- **Choices:** *Recognise him:* 5 Clothes or 10 Cloth and one crew who must bow, and he guards this area for you, and after each Storm asks for 5 of whatever you have most of; *Feed his people:* 15 Rations or 20 Meat through a **second** lane behind him, and all 12 move to your colony and the king stays, ruling nobody; *Pay the toll:* 20 of whatever you have most of after each Storm, and you may use his Glade and its two Crystal Deposits; *Take the gate:* six fighters, and you get the store, and every neutral people on the Map hears of it, which costs 3 Renown and leaves you with a grudge of each of them, as after an attack.
- **If ignored:** the lane is shut for a Weather cycle and the kingdom grows: two more subjects after each of three Storms, and they guard it. Whoever stops paying him gets the same guards.
- **In Short Economy:** two parties can recognise him for 3 Clothes or 10 Fibre each, and he sells both the same free Claim. He is a king, not a lawyer. *Feed his people* costs 15 Rations or 20 Berries and brings 20 Planks and 15 Cloth out of his store.

### The Answering Well

![A Worker leans over a glowing well, next to a row of hats](art/glades/answering_well.webp)

A stone well. If you shout into it, it answers, in your own voice, and a little too late. There is a row of hats next to it.

- **You see first:** your Worker's own voice, asking it to come closer.
- **Inside:** something that wants company. Clock: once a minute it calls one Worker by name from the nearest base. The Worker walks there, takes off their hat and listens.
- **Choices:** *Send something down:* 10 Planks, Metal or Bricks, and 30 Wood, Ore or Clay come up, once per Good; *Climb down:* 5 Cloth for a rope and one crew for two minutes, and all lost Workers come up, and three that were never yours; *Close it:* 10 Stone and 3 crew for 45 seconds, and silence, and the hats stay; *Tell it a lie:* one crew for 20 seconds, and for the next two minutes the well calls Workers from the nearest rival, one every 30 seconds.
- **If ignored:** you lose the work of one Worker per minute. They aren't harmed. Order them home, and they come, and pick up their hats.
- **In Short Economy:** trade ten fine things for thirty simple ones: Planks, Metal or Rations for Wood, Ore or Grain. It doesn't sound good, until you see today's price of Ore. *Tell it a lie* is free and makes one building of the nearest rival stand still for a minute.

### The Long Walk Home

A crashed courier ship, with its cargo and five of its crew still inside. The engine ticks. It ticks a little faster than before.

- **You see first:** a trench through the Cover, already half grown over.
- **Inside:** five people, an engine that will burst, and sealed cargo. Clock: three minutes, and there is no time for everything.
- **Choices:** *Cut the people out:* 3 Tools and 3 crew for 90 seconds, and five people join you, and the engine then takes the cargo with it; *Cool the engine first:* 25 Water or Ice and 4 crew for 60 seconds, and you have time for both, the five and 10 Tools, 10 Parts and 5 Medicine, but the people come out hurt; *Take the engine:* 2 crew for 40 seconds for a strong Generator that one of them must carry home slowly, and the people get out by themselves and join the nearest rival; *Push it off the edge:* 6 crew for 30 seconds, and it bursts below and opens a Crystal Deposit, with the people already on the grass, cold and with nothing.
- **If ignored:** it bursts. The five got out in time, and walk to the nearest base that isn't yours.
- **In Short Economy:** three answers and three Sides, so everyone gets something. The first one there chooses between the people (3 Tools or 10 Planks, for a Claim and 60 Credits), the engine (free, and one building works faster for three minutes) and the cargo (free, 8 Parts and 8 Medicine), with the others standing behind and coughing.

## Forbidden Glades

Three standing stones. There are one or two on a Map, always between Sides, and everyone knows when one opens, and what is inside. In a Long match the four Ruins are Forbidden Glades of their own. Each changes the match. You should want to open one, and also want somebody else to do it first.

### The Old Shoulder

![Workers mine crystal on the back of a sleeping stone giant whose eye is slightly open](art/glades/old_shoulder.webp)

The hill has a face. It is lying on its side, asleep, with a forest on its back and Crystal along its spine. One eye is not quite shut.

- **You see first:** no birds. The ground goes up and down, very slowly.
- **Inside:** a giant the size of a base. **When it opens:** a sleep bar appears that every Side can see.
- **Choices:** *Mine it asleep:* one Worker for each load of Crystal, as often as you like, and each load wakes it a little, and quiet minutes let it sleep again; *Wash it and wake it:* 60 Water, 20 Salt and 6 crew for three minutes, and it gets up, stretches, and walks **straight ahead** to the edge of the Map, through everything; *Turn its head first:* the same Goods plus 20 Clothes for ropes, five minutes in place of three, and "straight ahead" is at the nearest rival. Either way the line is drawn on everybody's Map for one minute before it goes; *Chain it down:* 20 Steel and 6 crew for four minutes, and the space under its ribs is the best shelter on the Map, for 40 people.
- **If ignored:** somebody will mine it, badly, and wake it by accident. Then it walks where it already looks. Check where it looks.
- **In Short Economy:** each Side may mine at any time. The one whose load wakes it pays for it: its walk closes one of that Side's Claims for two minutes. A game of nerves with a public bar.

It removes everything it crosses except HQs, and no pathfinding is needed. A Camp has room for six people, so turning its head takes longer and not more of them.

### The Chained Star

![A small burning star held above the ground by chains, one of them broken](art/glades/chained_star.webp)

A star, a very small one, on four chains. One chain has let go. All trees lean away from it.

- **You see first:** no birds, no snow, and light under the Cover at night.
- **Inside:** more heat than anyone needs. **When it opens:** the area becomes warm and bright for every Side, and the last three chains break after twelve minutes.
- **Choices:** *New chains:* 15 Steel and 6 crew for three minutes for more power than your whole colony has, visible to everybody, and from now on you have something to defend; *Put it out:* 100 Water or Ice, and the cold heart that is left is worth one Nexus Core, and a spark of it is the Pocket Star; *Cut the rest:* fighters break the three anchors, and it rises and drifts slowly toward the tallest building on the Map, whoever owns that, and burns what is below; *Let it burn a hole in winter:* 2 crew and one Instrument during a Storm, and that Storm ends at once for everybody, and the star is used up.
- **If ignored:** twelve minutes, and the third Choice happens by itself. Count your floors.
- **In Short Economy:** whoever takes it, for 15 Planks, runs everything without fuel for three minutes. Then the rival with most Credits must buy it, and so on, each time for less. The last one pays for the damage in Credits. Or somebody brings Ice or Stone and puts it out.

### The Door That Knocks

![A round steel door with three red locks and dents that point outward](art/glades/door_that_knocks.webp)

A steel door in the rock, as wide as a road, with three locks. The dents in it come from the inside. Something knocks: three times, then a pause, then three times.

- **You see first:** no birds, and a knock that you feel in your feet.
- **Inside:** you don't know, and for once the panel says so. It is always one of three things, and the knock tells you which, if you have learned it. **When it opens:** all Sides hear the knocking until somebody answers.
- **Choices:** *Knock back:* 3 Instruments and one crew for three minutes, copying the rhythm, and the door opens politely; *Blow the locks:* 40 Ammo and one minute, and the door opens rudely, with twice the contents and an angry host; *Weld it shut:* 12 Steel and 4 crew for two minutes, and silence, so your people sleep well again and are content for a while, and what you learned about the door gives 100 Knowledge; *Go away and let it get out:* free, after ten minutes the door opens by itself, and whatever comes out follows the nearest lane, so it matters whose lane is nearest.
- **If ignored:** see the fourth Choice. You will wish you had cut your lane on the other side.
- **In Short Economy:** each of the three locks costs Planks, and any Side may open any of them. When all are open, each lock before the last one brings some Metal, and the last one brings a Claim and Parts. So nobody wants to be first, and nobody wants to miss it.

Three quick knocks mean a **Warden**, a machine that thanks you and guards one building for good. Three slow knocks mean **Husks**, ten hungry things that attack whoever is closest. An uneven knock means a **prisoner**, who knows where all Relics on this Map are.

### Where It Is Later

![A stone clock as big as a gate. A young Worker walks in and an old one comes out](art/glades/where_it_is_later.webp)

A stone clock you can walk through. On the left, the tree is in leaf. On the right, the same tree is dead. A Worker walked in this morning, and has just come out with a beard.

- **You see first:** no birds, and footprints that are older than they should be.
- **Inside:** time runs four times as fast. **When it opens:** nothing, at first.
- **Choices:** *Settle in it:* 20 Planks and 2 crew, and any building placed inside works at three times its speed, and its crew is old after one Weather cycle and must be replaced; *Send the scholars:* 4 crew and 30 Rations, and in 30 seconds they do the work of a lifetime, which finishes one technology of your Tier from start to end, and they retire; *Stop the clock:* 5 Instruments and 4 crew for three minutes, and the Glade is normal, and you own the Relic called the Slow Hour; *Dump a danger here:* the clock of the nearest other open Glade is over in a moment, and nothing comes of it.
- **If ignored:** nothing happens. It never harms anyone who stays outside.
- **In Short Economy:** one building in it makes three times as much for four minutes, and is then worn out until somebody repairs it. The market gets the Goods all at once, so choose something nobody else makes. Second pick: *Send the scholars* for one Patent.

**Cost to build:** medium. Speed is set per building and per Choice. Units inside don't walk faster.

### The Colony That Was You

A base, abandoned long ago. It has your Faction's buildings and your colours, faded. The HQ has your number of bells. The last page of the diary is the date of today, and the year can't be read.

- **You see first:** no birds. Lights, at night, in rows that you know.
- **Inside:** a small ruined base of the Faction that opened the Glade, and the reason it failed. **When it opens:** the next Storm to begin is one step harder for everybody, because this has happened before.
- **Choices:** *Read the diary:* 2 crew for two minutes, and you learn what ended it: you know the next Storms from now on, and one technology against Storms or hunger costs half from now on; *Move back in:* 40 Planks, 20 Bricks, 60 of the Good you have least of as you choose, and 6 crew for four minutes for a second HQ with homes beside it; *Bury what is left:* 20 Stone and 4 crew for two minutes, and your people are at peace, with content that lasts for two Storms; *Strip it:* 4 crew for 90 seconds for a large pile of your own Faction's Goods, and everyone at home hears where they came from.
- **If ignored:** its lights go on after every Storm, and one Worker per Storm goes there to start the shift. They think they are at home.
- **In Short Economy:** you find your own old books. *Read* lets you hear all news before the others for six minutes. *Strip* is a full warehouse of Goods you can make anyway, which is only useful if you have been buying them.

For the Clankers, the last Robot is still standing at the lever. The shift report says "no change" four thousand times.

### The Green Heart

![A glowing green heart in a cage of roots, with a Worker and an axe in front of it](art/glades/green_heart.webp)

This is where the Thicket comes from. A heart as big as a House beats in a cage of roots, and with every beat something grows somewhere.

- **You see first:** no birds, and the lane you cut yesterday is narrower today.
- **Inside:** the thing that hides all other Glades. **When it opens:** the lanes into every other Glade grow narrower by one cell a minute, but the last way in stays open, and no Cover grows where none stood before.
- **Choices:** *Give it a garden:* 5 Herbs and 5 Water after every Storm, and it grows for you, which is Wood each time, until it gets none, and you can plant **Thorn Hedges** from then on, which nobody walks through and which prick whoever strikes them; *Salt the ground:* 30 Salt and 4 crew for two minutes, and it dies, and so does the Cover of every Glade in a wide circle; *Move the stream:* 20 Stone and 6 crew for three minutes, and it sleeps, and all Thicket on the Map thins to one cell, for every Side; *Cut it out:* many fighters, and you carry home Wood, the Herbs that grow on it and a seed that explains one technology of Tier III from start to end.
- **If ignored:** the forest slowly takes the Map. Wood is cheap, roads need care, and late in the match the way to the enemy is a tunnel of leaves.
- **In Short Economy:** for five minutes after it opens, Wood is cheaper and Charters are half as dear again, for everybody. *Move the stream* costs 20 Stone or 16 Planks, and Sides can pay that together, at least 5 each: when it is paid, everyone who paid gets a Claim, and when it never is, the Goods come home. *Give it a garden* much Wood for Rations, and whoever comes last takes a branch.

In worlds without trees, the Heart is made of ice, sand or salt. It behaves the same way, and it is no friendlier.

### The Empty Court

![Seven stone jurors sit in a half circle around an empty wooden chair in a beam of light](art/glades/empty_court.webp)

Seven stone jurors and one empty chair. The chair is new. When a Unit steps in front of it, all seven heads turn.

- **You see first:** no birds. Your Workers speak quietly and don't know why.
- **Inside:** a court that has been in session for a long time and judges **Sides**. It remembers everything that happened in this match. **When it opens:** nothing at first, except that it starts writing things down.
- **Choices:** *Bring a case:* 10 Clothes and one crew for one minute, against the Side that did you most harm in the last ten minutes, and it pays you back exactly what you lost, as far as it has it; *Sit in the chair:* one crew forever, and once per Weather cycle you may forbid all attacks on the Map for one minute; *Confess:* one crew for 30 seconds, and the court lists your worst deed in public and then forgives it, so nobody can bring a case for it; *Break the bench:* many fighters, and one Relic below it, the Honest Bell or the Empty Coat, and from then on nobody in this match can be sued for anything.
- **If ignored:** a rival will remember what you did in minute 20, and has all the time to find ten Clothes.
- **In Short Economy:** this is where Schemes come home. Sue the Side that used Schemes on you, and it pays what they cost, plus half. Or take the bell down for five Tools. After the Court opens, Schemes get noticeably more polite.

## Ruins and Relics

Some Glades leave something behind that changes how a Side plays. A **Ruin** stays where it is, so you defend it. A **Relic** is one object that a Unit carries, so it can be stolen on the way or later. A Side may own any number of Ruins, but only **one Relic works at a time**. It is the one put down last. In Short Economy a Relic can be sold, and nobody can steal it, and there are no Ruins. A Ruin needs no crew and no power.

### The Nail

![An iron nail as tall as a tower with a ring of clouds around its head](art/glades/the_nail.webp)

A Ruin. An iron nail, as high as a tower, driven into the ground by somebody with a very large hammer. The weather goes around it.

- **Does:** no Storm comes within 15 cells. No shelter, no damage, no closed roads. The best place on the Map for a second base.
- **Price:** the Storm that doesn't fall there falls elsewhere. Every Storm lasts one minute longer for everyone, and for your first base as well.
- **Rivals can:** bring it down, like any building, and all the Storms it kept away arrive at once, on whoever stands there. Whoever finds it first may also pull it out in place of claiming it: a lot of Steel, and the next Storm begins now. While a Storm is on, that has to wait until it is over.

### The Deep Cellar

![A stone cellar door in a hill, warm light inside and a thin hand on the step](art/glades/deep_cellar.webp)

A Ruin. A warm cellar that goes down further than anyone has counted. Goods put in one door come out of another.

- **Does:** all your buildings within 15 cells share one inventory with it. No hauling inside that circle. In a Long match this is one small piece of Short Combat, and it feels like cheating.
- **Price:** one in ten Goods is gone after each Storm. Nobody has seen who takes it. There are small bones on the steps, and no complaints about quality.
- **Rivals can:** build next to it. The Cellar doesn't know about Sides, and shares with everybody in the circle.

### The Mould

A Ruin. A casting mould as big as a House, with a shape you set yourself.

- **Does:** choose **one** of three Goods, once. The Mould makes it straight from its Raw resources, and skips every step between. Steel from Ore and Coal. Clothes from Fibre and Herbs. Engines from Ore, Coal and Crystal. Nexus Cores don't fit in it, because somebody tried.
- **Price:** the choice is for good, and your other buildings that make this Good stop. Your whole supply now stands in one place.
- **Rivals can:** see from outside what you chose. Now they know which road to cut, or which Good to buy up.

### The Lamp Road

A Ruin. A row of stone lamps across half the Map. They light up two by two, if somebody feeds them.

- **Does:** whoever finds the last lamp raises up to nine, in line with their HQ, for Stone and Glass. Between two lamps that burn, everybody walks at three times their speed. It needs no road. An army crosses the Map before its Bread is stale.
- **Price:** one Coal per lamp per minute, and each lamp needs its own delivery. Let one go out and the row has a hole.
- **Rivals can:** use every lamp that burns. They can also knock one down, and wait in the dark for the people who thought it was on.

### The Honest Bell

![An old bell with a glowing crack, and a stranger who is about to cover it with cloth](art/glades/honest_bell.webp)

A Relic. A cracked bell that can't stand secrets. Put it on any of your buildings.

- **Does:** it rings when a rival's Unit comes within 25 cells, through every disguise, tunnel and fog. In Short Economy it names whoever used a Scheme on you.
- **Price:** it is honest in all directions. When **your** fighters leave the base, every rival hears it. When you use a Scheme, everyone knows.
- **Rivals can:** carry it off. It takes one Unit 20 seconds beside the building, and the bell rings while they come. Or wrap it up where it sits, for 5 Cloth and 10 seconds: it keeps quiet, and nobody tells its owner. One of the owner's people who looks at it takes the Cloth off.

### The Empty Coat

![A long coat with hat, scarf and hammer stands up by itself, with nobody inside](art/glades/empty_coat.webp)

A Relic. A long coat that gets up in the morning and goes to work. There is nobody in it. It is the best colleague you ever had. It hangs under the bench of the Empty Court, in Long matches only.

- **Does:** it fills a whole crew in any one building, day and night, in every Storm, and needs neither food nor bed.
- **Price:** you don't decide where. After each Storm it walks to the building on the Map with the **most empty crew places**, and works for whoever owns it.
- **Rivals can:** offer it a better job. Build something big, put nobody in it, and wait at the door. You can win it back in the same way.

### The Slow Hour

A Relic. An hourglass, and the sand falls when it feels like it. It comes from Where It Is Later, if you stop the clock.

- **Does:** once per Weather cycle, stop everything in a small circle for one minute: a clock in a Glade, a fire, a siege, a Storm above one House. In Short Economy, freeze the price of one Good for 30 seconds, every four minutes.
- **Price:** the minute has to come from somewhere. Your HQ stands still for the same time, and everybody sees it.
- **Rivals can:** use that minute. A stopped HQ can't answer, and people who saw the sand fall know where you are looking.

### The Pocket Star

A Relic. A spark from the Chained Star, in a lantern. It comes from the Glade if you put the star out and look carefully.

- **Does:** in a building it is a Generator and a Pylon in one, and one Unit can carry it. A base that has just lost its power is running again in a minute. Wherever it is, no Storm harms anybody beside it, so an army that carries it ignores the weather.
- **Price:** everyone sees it, always, through every fog. It is a dot on all Minimaps.
- **Rivals can:** hit the carrier. The lantern breaks, it burns in a circle, and whoever picks up the spark next has the same problem.

## Glades and Factions

Some Factions look at a Glade and see something the others don't. Each gets one **extra** Choice, in one or two places. It isn't always better. It is always more like them. The panel shows the extra Choice to that Faction only, so rivals may wonder what is taking so long.

| Faction | Where | Only they can |
| --- | --- | --- |
| Unresting | Roll Call | *Take the roll:* a Gravecaller reads the names as the officer. All 12 join as Shamblers. The bell rings for them after every Storm, and one lies down for good each time |
| Clankers | Nobody Turned It Off | *Relieve the shift:* the foundry checks a Robot's serial number and hands over. It works for them at full speed and never bursts. It also adds its unfinished order: 200 plates, delivered to an address that is now a lake |
| Sylvaren | The Green Heart | *Listen to it:* no Goods, 6 crew for a whole Weather cycle. It stops growing by itself, and every elven building on the Map gains one age. A rival who cuts it later takes that away again |
| Silkbound | The Weaver Overhead | *Greet a cousin:* she shares her web. It becomes a Spindle that belongs to them, as strong as she is. She keeps the cocoons, and it's rude to ask |
| Torrin | The Old Shoulder | *Say good morning:* a giant sits next to it for three minutes. It wakes, talks about the weather and gives one lost giant back. Then it goes back to sleep, on its other side |
| Tempestari | The Penned Storm | *Open the gate:* it is a Storm Cloud, and it joins them for the whole match. It hates masts, so they can never build Lightning Rods below it |
| Mycelate | The Mushroom Choir | *Join in:* the choir counts as part of the network, however far away. It shares all damage, and hurting the choir now hurts them |
| Underkarn | The Door That Knocks | *Use the back door:* dig a Depth here, and see what is inside before deciding. They then choose with open eyes. The digging can be heard, and the knocking gets faster |
| Registry | The Empty Court | *Appeal:* a demon lawyer gets one clause of a signed Pact struck out. In return, the Court keeps the lawyer. A Hero is gone until the next Weather cycle |
| Aeonshell | Where It Is Later | *Borrow from it:* any one building or Unit, now, and the clock collects the Debt later. The interest is time: their Units are slow until it is paid |
| Blackquill | The Stuck Merchant | *Read the notebook:* the merchant wrote down what everybody owns. They see one rival's whole Stockpile for the rest of the match. The merchant notices a page is missing, and prices rise |
| Larderfolk | The King of Here | *Invite him to dinner:* one Feast, with a chair for the king. He gives up the crown before the dessert. The next Feast must be better, or he remembers that he was a king |
| Pyrekin | The Chained Star | *Pray:* their Units burn down no more while they are in its light. They will not leave it alone, though, and each one ordered away burns twice as fast for a while |
| Lingering | The Colony That Was You | *Move in, properly:* their Ghosts possess the ruins, and the whole dead base stands up and walks home. It takes one trip, and then it is only bricks |
| Nullborn | Any Glade | *Eat it:* contents, danger, Deposits and all, for a lot of Void. A Rift stays behind. No reward, no Relic, no story. The other Sides find a hole where the fun was |

**As it is built:** of these Factions only the Clankers and Blackquill can be played yet, and both have their Choice in both modes. The others get theirs with the Faction. The Clankers pay their old order in parts: Metal after each of four Storms, or once a minute in Short Economy. In Long Combined there are no market prices, so no merchant talks to a Blackquill that took the page.

Living Factions meet their **own** people in The Colony That Was You. The ruin uses the building models the game already has, with a faded colour and holes in the roof. It is the cheapest good Glade in the list.

## Combining contents

23 Glades sound like many, but a player who has seen them all knows all answers. So the generator doesn't place finished Glades only. It builds each one from **parts**, and the parts change what the right answer is.

### Five parts

Every Glade is one card from each row. The centre is one of the places on this page. The rest is drawn to fit.

- **Rule:** Cover, Ground, Centre, Twist, Prize. Each part has a value in points, good or bad. A set of matched Glades has the same total, so different contents are still fair.
- **You decide:** the same Centre, differently. The Chained Star in blue ice melts its own Cover, and everybody walks in. Roll Call with Twins has two bells that answer each other.
- **Rivals can:** know the Centre by its sign, and still be wrong about the rest.

| Part | What it adds | Examples |
| --- | --- | --- |
| Cover | How you get in, and what noise it makes | Thicket, Rockfall, Blue ice, Fogbank, Dune, Salt crust, Old wall |
| Ground | One to three Deposits, at least one of a kind that is rare near the HQs | Crystal and Water, Clay only, one huge Coal Deposit |
| Centre | The question | The 23 places above |
| Twist | One changed rule. None for a third of all Glades | See below |
| Prize | A small extra that comes with **every** Choice | Knowledge, a Trader's map, a lost Worker, a Relic in one of ten |

### Twists

One changed rule per Glade, shown in the panel when you open it.

- **Somebody was here:** one Choice is already half done, by a crew that left in a hurry. It costs half. You may ask why they left.
- **Twins:** two Glades share one Centre. What you do in the first also happens in the second, and to whoever is in it.
- **It closes:** the Cover grows shut again after five minutes. Bring lanterns, Rations or a very good plan.
- **Only in the Storm:** the Choices can only be started while a Storm blows. Everybody else is in a shelter.
- **Wrong stone:** one of the standing stones has fallen over. You see it lying there. Count again.
- **Moved in:** a second, smaller danger lives here too. The Weaver above the Kettle Spring. Solving one changes the other, because steam and webs don't mix.
- **Good neighbours:** a neutral settlement lives next to it and watches. Gentle Choices give Renown, rude ones cost it.

**As it is built** ([ADR 0048](../../adr/0048-a-glade-is-put-together-from-parts-by-one-set-of-rules.md)): half of all Quiet and Perilous Glades are put together, and two thirds of those have a Twist. The others are whole, as this page tells them. All numbers are in `Game/Glades/Parts/`.

- **Long Combined** has all seven Twists. **Short Economy** has four: it has no Weather to wait for, no lanes that could close, and everybody goes to the same Glade, so there is no twin.
- **Ground** is in Long Combined only. In Short Economy nobody works a Deposit without a Claim.
- **Twins** are near the HQs of two rivals, one each. In a match of three somebody would be left over, so there are none.
- **It closes** once. The Cover waits until nobody is in the lane. Whoever is inside then cuts a way out, or stays.
- **Moved in** brings a weaver above, two standing dead or three hungry robbers. They slow all work down, and have Choices of their own that leave the others. Any other answer drives them off as well, and then there is nothing more to get from them. Creatures of two kinds never share a Glade, so nobody moves in with the Lamp Mother.
- **Good neighbours** are the people whose settlement lies nearest to the Glade, and the card names them. A gentle Choice gives 2 Renown and raises their liking by 1 at once, a rude one takes as much of both. While they bear a Side a grudge, only its Renown changes. So one deed can raise a flag, or lower it. They are neighbours by distance only: no settlement is put beside a Glade. In a match without peoples there is only the Renown. In Short Economy the market hears of it instead, and the price of your Shares moves for two minutes.
- **The Prize** goes to the first who answers in Long Combined, where one crew can answer often, and to every party in Short Economy.
- **Blue ice, Fogbank and Dune** each come only in their own world, as do Scrap wall, Slag and Bristles. Rule 2 is about Salt, which neither water nor plants stand.

### Rules that keep it sensible

The generator is allowed to surprise, not to be stupid. The checks are simple tags on every part, such as warm, wet, dead, alive, machine and people.

1. **Signs are made from tags,** last of all. So a sign fits whatever was drawn, and a new part gets its sign for free.
2. **Opposites need a reason.** Cold cover and a warm centre are allowed, because the ice melts and makes a stream. A wooden cottage in lava isn't.
3. **No Centre twice in a match,** except as Twins and in the matched hands near each HQ.
4. **Every Choice can be paid on this Map.** If the Map has no Meat, the Weaver takes Rations. Each Choice names a kind of Good first and a certain Good second.
5. **New before old.** The Host's game remembers the last 20 Centres it used and prefers others. In a LAN match only the Host's list counts, and it goes into the Match settings, so a Replay still fits.
6. **Something for everybody.** If a Faction in the match has an extra Choice somewhere, that Centre is a little more likely, in a place all Sides can reach.

### Three Glades it could build

| Cover | Ground | Centre | Twist | What happens |
| --- | --- | --- | --- | --- |
| Blue ice | One huge Coal Deposit | The Chained Star | None | The ice is gone one minute after the first cut. No lane, no hiding, and a hill of fuel nobody needs once they own the star |
| Fogbank | Clay only | The Weaver Overhead | Twins | Two webs, two lanes, two Sides. If yours walks too heavily, **theirs** wakes up. Neither can see who did it |
| Old wall | Crystal and Water | The Quiet Herd | Somebody was here | The gate was shut from outside, and the Salt is still on the ground. Five gentle animals, one good question: who wanted them to stay in? |

## Open questions

- **Should near Glades be the same for each Side, or only worth the same?** Suggested: the same small hand of contents, in a different order. It is easy to balance and gives players something to guess. Glades between Sides are unique.
- **May a Side open a Perilous Glade next to a rival and leave?** Suggested: yes, but cutting is slow and visible, and the clock is always long enough for the victim to use the cheapest Choice. If tests show it is only annoying, the clock follows whoever opened it.
- **Do Glades belong in Short Combat too?** Suggested: not in the first version. Later, two or three Quiet Glades with a single Choice could work, but Map objectives do that job already.
- **How much text is too much?** Suggested: one sentence of story and three lines of Choices on the panel, never more, and the match doesn't pause. The jokes must fit in the first sentence.
- **Should the Door That Knocks be allowed to keep its secret?** Suggested: yes, as the only exception, because the knock tells players who have learned it. If it feels unfair, the panel shows the meaning after a player has heard each knock once.
- **Can the creatures (the Lamp Mother, the Weaver, the Old Shoulder) share one simple system?** Answered: yes ([ADR 0043](../../adr/0043-a-creature-has-one-goal-and-a-clock-ends-in-effects.md)). They are neutral Units with one goal at a time from a short list: stand, wander, guard, hit back, come home, follow what was taken, visit a building, leave. If a creature needs more than two sentences, it is too complicated. The Old Shoulder is no Unit: it is a straight line that removes what it crosses ([ADR 0045](../../adr/0045-a-relic-and-a-ruin-are-data-made-of-powers.md)).
