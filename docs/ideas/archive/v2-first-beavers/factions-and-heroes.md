# Faction and Hero ideas

A brainstorm to pick from. Nothing here is decided. The target is 20 Factions: the Clankers, the Elarans and 18 of the 40 below. Numbers 31 to 40 were added later and deliberately ignore the living baseline.

It builds on [vision.md](../../../vision.md), [ADR 0017](../../../adr/0017-living-factions-share-a-baseline.md) and the names decided in #55. All names are placeholders. There are no balance numbers.

For easier reading, open [site/index.html](site/index.html) in a browser. It shows the same ideas one Faction at a time. After editing this file, run `uv run docs/ideas/site/build.py` to update it.

## How to read an entry

- **Rule:** the one thing that makes the Faction play differently. If it isn't fun on its own, drop the Faction.
- **Fighters:** the starting Combat units.
- **Goods:** what it uses beyond, or instead of, the shared Wood, Ore, Crystal and Metal.
- **Other modes:** what it brings to Short Economy and Long matches.
- **Weak to:** how you beat it.
- **Heroes:** a passive (**P**) and two abilities the player casts (**1**, **2**).

Unless its Rule says otherwise, a Faction follows the living baseline: people arrive for free up to Housing, Workers Retrain into fighters and back, and industry needs a crew.

## Concept art

All 40 Factions, the Clankers and the Elarans have models and ability icons. Each picture shows two Heroes, one or two other models and six icons. A hexagon is a passive and a square is an ability to cast.

- **Models:** [concept-art](concept-art/) has one Blender file per Faction, with each model in its own collection. Models are in metres, stand on the origin and face -Y, and each is one mesh of about 250 to 3,100 triangles. The material `side_color` is the part to recolour per Side. There are no rigs or animations.
- **Icons:** [concept-art/icons](concept-art/icons/) has one SVG per ability.

They are concepts for judging shapes and style, and nothing in the game uses them.

## Overview

**New tech** is a guess at how much the simulation must learn before the Faction works in Short Combat. Low means mostly data and small rules. Medium means a new system that works with today's pathfinding and Map. Seven ideas were High because they changed the pathfinding, the terrain or the Map. They have been reworked, so nothing is above Medium now. ★ marks my pick of 18.

| # | Faction | People | Rule in short | New tech |
| ---: | --- | --- | --- | --- |
| 1 ★ | Tailwrights | Beavers | Dams spread shallow Ponds that link their Lodges | Medium |
| 2 ★ | Sylvaen | Elves | Buildings are grown and strengthen with age | Medium |
| 3 ★ | Underkarn | Dwarves | Dig buildings deeper instead of building more | Medium |
| 4 ★ | Snaggletooths | Goblins | Build from the Scrap of everything destroyed | Low |
| 5 ★ | Unresting | Undead | Raise the fallen of both sides | Medium |
| 6 ★ | Mycelate | Fungus folk | Linked buildings share all damage | Medium |
| 7 ★ | Combhold | Bees | Buildings that touch power each other | Low |
| 8 ★ | Windhoof | Centaurs | The whole base packs up and moves | Medium |
| 9 | Torrin | Stone giants | Six tall giants who sit down to become buildings | Medium |
| 10 ★ | Brineguard | Octopuses in walking suits | Losing the suit doesn't lose the pilot | Medium |
| 11 | Echoveil | Bats | See in pulses, through Cliffs | Medium |
| 12 ★ | Facetborn | Living crystals | Triangles of Units form force fields | Medium |
| 13 | Cogwick | Gnomes | People never fight; their contraptions do | Medium |
| 14 ★ | Gorrakai | Orcs | Swear Oaths in public, get paid for keeping them | Low |
| 15 ★ | Blackquill | Crows | Steal Goods from enemy Stockpiles | Low |
| 16 | Gilded Mire | Toads | Hire fighters on contracts that run out | Low |
| 17 ★ | Aeonshell | Tortoises | Build now, pay later | Low |
| 18 ★ | Cinderhoard | Kobolds | Unspent Goods make them stronger | Low |
| 19 | Rimefolk | Penguins | Stronger the closer they huddle | Low |
| 20 | Pyrekin | Living flame | Units burn down and must be fed | Low |
| 21 ★ | Gelatinate | Slimes | Eat a Good to change job, split on death | Low |
| 22 ★ | Silkbound | Spiders | Ride cables strung between Spindles | Medium |
| 23 | Nine Courts | Cats | A shared pool of nine extra lives | Low |
| 24 | Masquerade | Mimics | Pass as other things | Medium |
| 25 | Ratline Union | Rats | Trains leave on a timetable everyone can see | Medium |
| 26 ★ | Tempestari | Storm djinn | Steer storm clouds over the Map | Medium |
| 27 | Athenaeum | Owls | Study enemy buildings, then build them | Medium |
| 28 | Nullborn | Void beings | Devour Deposits and travel between the Rifts left behind | Medium |
| 29 ★ | Larderfolk | Halflings | Choose the next Feast for the whole Side | Low |
| 30 | Thistledown | Rabbits | The more there are, the faster more arrive | Low |
| 31 | Kilnborn | Clay golems | A fixed amount of Clay, recast at will | Low |
| 32 | The Lingering | Ghosts | Possess trees, rocks and wrecks | Medium |
| 33 | Somnari | Living dreams | A Sleeper dreams free Units that fade | Medium |
| 34 | Greyfall | Nanite swarm | Buildings and Units turn into each other | Medium |
| 35 | The Gambit | Chess pieces | Sixteen pieces, no more, but Pawns promote | Low |
| 36 | Fablefolk | Living stories | Three Acts, each with a new roster | Low |
| 37 | The Monoliths | One creature in two bodies | One Monolith walks, the other is the base | Medium |
| 38 | The Quiet Signal | A thinking message | Copies what enemy buildings make | Medium |
| 39 | Afterimage | People in a loop | Record Orders, and Echoes repeat them | Medium |
| 40 | The Registry | Demons | Pay with permanent losses | Low |

---

## Heroes for the two existing Factions

These are candidates for the "who are the two Heroes" question in #80.

### Clankers (Robots)

![Clankers concept models and ability icons](concept-art/cards/clankers.png)

- **Foreman-01**, a support. The first Robot ever switched on. It still keeps the shift schedule.
  - **P, On Schedule:** nearby production, refining and Turrets run faster.
  - **1, Overclock:** target friendly Robots move and fire faster for a while, then run slow for the same time.
  - **2, Drop Turret:** deploys a temporary Turret that fires from its own small Magazine.
- **Bulwark**, a tank. A walking blast door with a personality to match.
  - **P, Spare Parts:** repairs itself whenever a friendly Robot nearby is destroyed.
  - **1, Lockdown:** plants itself as a wide wall that stops shots and blocks movement. It can't act until it packs up.
  - **2, Magnet Pulse:** drags nearby enemy Units toward it.

### Elarans (Humans)

![Elarans concept models and ability icons](concept-art/cards/elarans.png)

- **Captain Maren Vale**, a frontline leader. She has done every job in the colony, badly at first.
  - **P, Many Hats:** Retraining takes less time for the whole Side while she is alive.
  - **1, Shield Wall:** nearby Guards block every ranged shot for a few seconds but walk slowly.
  - **2, To Arms!:** nearby Workers fight as Guards for a short time, then return to what they were doing.
- **Archmage Ysolde Tarn**, a ranged caster. She drinks from the Mana Well before the Mages do.
  - **P, Overflow:** nearby Mages sometimes fire without spending Mana.
  - **1, Mana Lance:** a piercing line of damage. It spends Mana from the Stockpile and grows with how much is put in.
  - **2, Open the Way:** a pair of linked portals for a few seconds. Anyone can use them, enemies included.

---

## The first 30 ideas

### 1. Tailwrights (Beavers)

![Tailwrights concept models and ability icons](concept-art/cards/tailwrights.png)

Cheerful engineers who believe any landscape can be improved by putting water in it.

- **Rule:** a **Dam** is a building that spreads a shallow **Pond** in a circle around it. Beavers move faster in a Pond and everyone else wades slowly. Lodges in the same Pond are linked underwater: go in one, come out of another. Destroy the Dam and the Pond drains. A Pond never blocks the way, so the paths across the Map stay the same.
- **Fighters:** *Gnawer*, melee, strong against buildings and brings back Wood from them. *Mudslinger*, ranged, slows its target.
- **Goods:** nearly everything is built from Wood alone, and Mudslingers fire **Mud**, made for free at a Pond.
- **Other modes:** Ponds drive water wheels for cheap power and float logs downstream for free.
- **Weak to:** losing one Dam at the wrong moment. The Mineral Planet needs an answer to its lack of Wood, such as damming coolant.
- **Heroes:**
  - **Grandmother Bramble**, a builder and siege Hero.
    - **P, Good Timber:** friendly buildings near her slowly repair.
    - **1, Emergency Dam:** drops an instant log wall that lasts a short time.
    - **2, Burst the Banks:** breaks a friendly Dam on purpose. A wave rolls out from it, shoving and damaging enemies.
  - **Skip Quicktail**, a skirmisher on a log.
    - **P, Slipstream:** leaves a wet trail that speeds up friendly Units.
    - **1, Log Roll:** rides a log in a straight line, knocking enemies aside.
    - **2, Tail Slap:** stuns enemies around him. The area is larger in a Pond.

### 2. Sylvaen (Elves)

![Sylvaen concept models and ability icons](concept-art/cards/sylvaen.png)

Patient gardeners who regard a sawmill as a crime scene.

- **Rule:** buildings are planted as seeds and **grow** with no Worker needed. They pass through Sapling, Grown and Ancient, gaining health and abilities with age. Workers tend Wood Deposits rather than felling them, so tended trees give slow Wood without running out. Living trees near an elven building give the elves sight.
- **Fighters:** *Thornbow*, long range and fragile. *Bark Warden*, a melee fighter who can take root to hold a spot.
- **Goods:** **Sap**, tapped from Ancient buildings. Thornbows fire it.
- **Other modes:** elves earn more the longer a forest stands, so rivals attack them by cutting trees.
- **Weak to:** early pressure. A lost Ancient building takes most of a match to replace.
- **Heroes:**
  - **Ithrenne Rootspeaker**, a controller.
    - **P, Old Growth:** plants near her age faster.
    - **1, Entangle:** roots enemy Units in an area.
    - **2, Awaken:** a friendly building gets up and fights for a while. It does its normal job again only after rooting.
  - **Caelith of the Last Arrow**, a sniper.
    - **P, Canopy:** cannot be seen near Wood Deposits unless enemies come close.
    - **1, Heartseeker:** a slow arrow across the Map that hits the first enemy Unit in its path.
    - **2, Seed Shot:** grows a small grove where it lands, blocking the way and giving sight.

### 3. Underkarn (Dwarves)

![Underkarn concept models and ability icons](concept-art/cards/underkarn.png)

Other people build up. Dwarves have never seen the point.

- **Rule:** a dwarven base has few buildings, and each can be **dug deeper** up to three times. Every Depth adds a new function, more protection and a slow, endless trickle of Ore. **Tunnel Gates** are ordinary buildings that come in pairs: order dwarves into one and they come out of the other a while later. Nobody can see or stop them on the way, but both ends can be attacked.
- **Fighters:** *Shieldbeard*, slow, heavily armoured melee. *Blaster*, throws explosive charges with a short range and a wide blast.
- **Goods:** **Powder**, made from Ore and Crystal, for Blasters and quick digging.
- **Other modes:** tunnels are roads that weather and raiders can't touch, but every one must be dug.
- **Weak to:** a siege. Losing one deep building loses a quarter of the base, and an enemy waiting at a Gate meets the dwarves one by one.
- **Heroes:**
  - **Thane Brunhild Oathanvil**, a tank.
    - **P, Book of Grudges:** deals more damage to each Side for every dwarven building it has destroyed.
    - **1, Hammerfall:** leaps to a spot and slams it, stunning nearby Units.
    - **2, Stand Fast:** nearby dwarves can't be moved, slowed or stunned, and take less damage.
  - **Old Dregg Deepdelver**, a sapper.
    - **P, Stone Sense:** sees enemies up on High ground and behind Cliffs within a short range.
    - **1, Burrow:** goes underground and comes up elsewhere, taking nearby friendly Units along.
    - **2, Undermine:** plants a charge under a building. It explodes after a visible delay unless a Unit stands next to it and defuses it.

### 4. Snaggletooths (Goblins)

![Snaggletooths concept models and ability icons](concept-art/cards/snaggletooths.png)

Nothing is rubbish. Some things just haven't exploded yet.

- **Rule:** everything destroyed near a goblin leaves **Scrap**, whoever owned it. Scrap builds most of what they have. Any goblin building can be **Cranked** to work much faster, but it takes damage and explodes if nobody turns it off.
- **Fighters:** *Stabber*, tiny and cheap, two per Housing space. *Boomer*, a rocket launcher that is powerful and slightly inaccurate.
- **Goods:** **Scrap** replaces most Wood and Metal. It can also be loaded as ammunition.
- **Other modes:** they buy other people's failures. In Short Economy they salvage sabotaged buildings.
- **Weak to:** a quiet match with no wrecks, and wide area damage.
- **Heroes:**
  - **Boss Grizzik**, in a badly built walker.
    - **P, Bolt It On:** picks up nearby Scrap to add armour.
    - **1, Shoulder Rockets:** fires a spread of rockets. More armour means more rockets.
    - **2, Eject!:** blows up the walker and lands on foot at a safe distance. The walker rebuilds from Scrap.
  - **Auntie Fizz**, a demolition expert.
    - **P, Rigged:** goblin buildings near her explode when destroyed, hurting only enemies.
    - **1, Sticky Bomb:** throws a bomb onto a Unit. It goes off after a few seconds, wherever that Unit has run to.
    - **2, Finders Keepers:** an enemy Construction site turns into Scrap over time while she stands beside it.

### 5. Unresting (Undead)

![Unresting concept models and ability icons](concept-art/cards/unresting.png)

An army that never disbanded because nobody signed the paperwork.

- **Rule:** nobody arrives. Units that die, on any Side, leave **Remains**, and *Gravecallers* raise them where they lie. A Graveyard slowly supplies a few Remains so they are never stuck at zero. The living crew rule doesn't apply: their buildings hold a bound spirit.
- **Fighters:** *Shambler*, slow melee in numbers. *Wailer*, short range, weakens enemies in front of it.
- **Goods:** **Remains**, which other Factions can clear away by ordering a Worker to bury them.
- **Other modes:** no food and no wages, but storms wash Remains away.
- **Weak to:** fights near the enemy's base, and burying after each battle.
- **Heroes:**
  - **Marshal Oswin the Late**, a leader.
    - **P, Still on Duty:** raised Units near him stand up again once after dying.
    - **1, Reveille:** raises all Remains in an area at once, for a short time.
    - **2, Last Charge:** nearby undead sprint and hit harder, and collapse at the end.
  - **Sister Pallor**, a drainer.
    - **P, Mourner:** heals from every death nearby, friend or enemy.
    - **1, Soul Tether:** links to an enemy Unit and drains it until one of them moves out of range.
    - **2, Quiet Ground:** marks an area where no Unit can heal or repair.

### 6. Mycelate (Fungus folk)

![Mycelate concept models and ability icons](concept-art/cards/mycelate.png)

One organism with many opinions.

- **Rule:** buildings must be placed on **Mycelium**, which spreads from every building. Connected buildings **share all damage** evenly, so a single one is very hard to kill. Cutting the Mycelium splits the network, and a small piece dies quickly.
- **Fighters:** *Capling*, melee, bursts into slowing spores on death. *Puffer*, lobs spore clouds that hurt over time.
- **Goods:** **Spores**, produced by the network. More connected buildings make more.
- **Other modes:** the network carries Goods underground without roads.
- **Weak to:** raids on the thin links, and damage to many buildings at once.
- **Heroes:**
  - **The Eldest Cap**, a slow, wise support.
    - **P, Walking Colony:** Mycelium grows under its feet and stays for a while.
    - **1, Fruiting:** Caplings sprout from Mycelium in an area. They are temporary.
    - **2, Reconnect:** joins two pieces of Mycelium in a line, however far apart, and heals both.
  - **Mother Morel**, an assassin made of rot.
    - **P, Contagion:** enemies she damages pass the poison to anyone they touch.
    - **1, Sporewalk:** melts into Mycelium and comes out anywhere on the same network.
    - **2, Bloom:** every poisoned enemy in sight bursts, taking the rest of its poison damage at once.

### 7. Combhold (Bees)

![Combhold concept models and ability icons](concept-art/cards/combhold.png)

An efficient monarchy with excellent snacks.

- **Rule:** buildings are six-sided in style and get a bonus for each **neighbour they touch**. The best layouts are dense, and the choice of what touches what matters. A gap for Units to pass through costs a bonus.
- **Fighters:** *Stinger*, one huge hit that kills the bee. *Drone Guard*, a defender that stays near the base.
- **Goods:** **Honey**, made from any Deposit's surroundings without using the Deposit up. It pays for arrivals, so population grows faster than for other Factions.
- **Other modes:** Honey is a luxury every rival wants. In Long matches the bees hibernate through cold storms.
- **Weak to:** area damage on a packed base.
- **Heroes:**
  - **Queen Amberlyn IV**, a ruler who works from the front.
    - **P, Royal Presence:** new Workers can arrive beside her instead of at a House.
    - **1, Royal Jelly:** a friendly Unit becomes stronger and larger for a while. A Stinger under it survives its sting.
    - **2, Swarm:** a cloud of bees follows a target Unit, damaging it and blocking its sight.
  - **Sir Bumble of the Wax Gate**, a knight.
    - **P, Waxen Plate:** the first hit after a pause in fighting does nothing.
    - **1, Seal the Cell:** covers a building in wax. It can't be damaged and can't work.
    - **2, Waggle Dance:** marks a place. Friendly Units moving toward it are faster.

### 8. Windhoof (Centaurs)

![Windhoof concept models and ability icons](concept-art/cards/windhoof.png)

To them, a house is something you haven't left yet.

- **Rule:** every building can **pack up** into a cart and unpack elsewhere, the HQ included. Packed buildings don't work and are easy to kill. Their Units are the fastest on the ground, and fire while moving.
- **Fighters:** *Outrider*, a mobile archer. *Lancer*, does more damage the further it has run.
- **Goods:** no Goods of their own. They have fewer and better Workers who strip a Cluster and move on.
- **Other modes:** they follow the best prices or Glades around the Map. In Long matches they need no roads and carry their Stockpile with them.
- **Weak to:** being caught packed, chokepoints, and Turrets.
- **Note:** a moving HQ affects the rule that a Side without an HQ is Defeated. The simple answer is that a packed HQ still counts.
- **Heroes:**
  - **Khanra Swiftmane**, a cavalry leader.
    - **P, Momentum:** gains damage and speed while moving, lost when she stops.
    - **1, Stampede:** nearby friendly Units charge in a line and push enemies aside.
    - **2, Lasso:** drags one enemy Unit behind her for a few seconds.
  - **Old Tamsin Far-Road**, a scout and quartermaster.
    - **P, Light Load:** nearby packed buildings move at full speed.
    - **1, Smoke Camp:** hides everything in an area from anyone outside it.
    - **2, Pitch Tents:** all packed buildings nearby unpack at once.

### 9. Torrin (Stone giants)

![Torrin concept models and ability icons](concept-art/cards/torrin.png)

Slow to anger, slow to walk, slow to stop.

- **Rule:** the Side has at most **six giants**, each worth a squad. They are twice as tall as other Units but no wider, like standing stones that walk. A giant can **sit down** to become a building: a quarry, a wall or a tower. It can stand up again at any time. Every giant that works is one that doesn't fight. Lost giants regrow slowly from a boulder at the HQ.
- **Fighters:** every giant, with a different attack depending on what it last ate: Wood, Ore or Crystal.
- **Goods:** they eat Raw resources directly and need no Metal.
- **Other modes:** each hauls a cart's worth of Goods at once.
- **Weak to:** being in two places at once, and hit-and-run.
- **Technical:** no wider than half a Build grid cell, so ADR 0016 holds. Sitting down follows the rules for placing a building.
- **Heroes:**
  - **Mount Aldra**, the oldest.
    - **P, Landmark:** friendly Units can shelter against her and take less damage from range.
    - **1, Landslide:** a wide cone of rocks that pushes enemies back.
    - **2, Become the Mountain:** turns into a temporary Obstacle that blocks the way and heals her.
  - **Pebble**, a very young giant, the size of a horse.
    - **P, Growing Up:** permanently grows larger with every building destroyed nearby.
    - **1, Skipping Stone:** throws a rock that bounces between enemies.
    - **2, Throw Me!:** the nearest giant throws Pebble at a spot.

### 10. Brineguard (Octopuses in walking suits)

![Brineguard concept models and ability icons](concept-art/cards/brineguard.png)

They crossed the stars in search of dry land and hate it.

- **Rule:** every fighter is a **pilot in a suit**. When the suit breaks, the pilot gets out and crawls home, and a new suit is only Metal and time. Pilots remember: each one gets better with every fight it survives. An octopus can also crew two buildings that stand next to each other.
- **Fighters:** *Harpooner*, pulls its target closer. *Pressure Suit*, melee, heavy, sprays water.
- **Goods:** **Brine**, made from Crystal at a Tidepool, refills suits.
- **Other modes:** strong on the Mineral Planet because suits ignore the air. Weak to drought.
- **Weak to:** hunting down the pilots, which are slow and helpless.
- **Heroes:**
  - **Admiral Octavia Inkwell**, an eight-gun gunner.
    - **P, Eight Arms:** fires at several targets at once.
    - **1, Ink Cloud:** enemies inside can't see or shoot out.
    - **2, All Hands:** pilots without a suit nearby each get a simple one for a short time.
  - **Doctor Mimsy**, an escape artist.
    - **P, Borrowed Hands:** when her suit breaks, she can climb into any friendly building and run it better.
    - **1, Hijack:** climbs into an enemy fighting machine, Turret or contraption and controls it for a while. Against living Units she blinds instead.
    - **2, Camouflage:** disappears while standing still.

### 11. Echoveil (Bats)

![Echoveil concept models and ability icons](concept-art/cards/echoveil.png)

They have never seen you, but they know exactly where you are.

- **Rule:** their Units see only a short way, but **pulse** regularly. A pulse shows every enemy in a wide area for a moment, through Cliffs and up to High ground. Players fight from memory between pulses. A pulse can be heard by the enemy.
- **Fighters:** *Swooper*, hops over a Cliff to attack, then rests. *Screecher*, a cone of sound that interrupts casting and firing.
- **Goods:** **Echo Crystal**, spent to pulse on demand.
- **Other modes:** first to find Glades and rivals' plans.
- **Weak to:** loud decoys and constant movement.
- **Heroes:**
  - **Duchess Noctelle**, a hunter.
    - **P, Heartbeat:** always sees wounded enemies within a wide range.
    - **1, Nosedive:** strikes a target within a pulse's range, wherever it stands.
    - **2, Hush:** an area where no abilities can be cast.
  - **Brother Sonar**, a blind monk.
    - **P, Perfect Pitch:** nearby bats' pulses come more often and make no sound.
    - **1, Standing Wave:** a wall of sound that bounces ranged shots back.
    - **2, False Echo:** creates copies of nearby bats that the enemy sees as real.

### 12. Facetborn (Living crystals)

![Facetborn concept models and ability icons](concept-art/cards/facetborn.png)

They consider geometry a martial art.

- **Rule:** three Units close enough to each other form a **Facet**, a triangle with a field inside. The Units in its corners decide what it does: shield, burn or slow. Losing one corner drops the field.
- **Fighters:** *Prism*, a ranged beam. *Bastion*, slow, strengthens the shield.
- **Goods:** only Crystal, for everything, and new people **bud from Crystal Deposits** they hold rather than from Houses.
- **Other modes:** at home on the Mineral Planet. Crystal is their food, material and money, so its market price decides their match.
- **Weak to:** knockback, pulling one corner out, and being cut off from Crystal.
- **Heroes:**
  - **Vertex**, a leader who counts as any corner.
    - **P, Fourth Point:** Facets that include Vertex can be far larger.
    - **1, Refract:** splits friendly beams that pass through it into three.
    - **2, Transpose:** swaps places with any friendly Unit in sight.
  - **The Flawed One**, cracked and furious.
    - **P, Shards:** taking damage sprays splinters at nearby enemies.
    - **1, Shatter:** breaks into several small copies. Any that survive join again as one.
    - **2, Resonance:** a hum that damages buildings and shielded Units more the longer it is held.

### 13. Cogwick (Gnomes)

![Cogwick concept models and ability icons](concept-art/cards/cogwick.png)

Why get hit yourself when you can build something that gets hit for you?

- **Rule:** gnomes **never fight**. They build **Contraptions**, which are slow machines that need one to three gnomes inside. A Contraption has slots for modules, such as a saw, a cannon, a repair arm or springs, that can be swapped in the field. Without a crew it stands still, and anyone can capture it.
- **Fighters:** *Pogo Frame*, light, one slot. *Stomper*, heavy, three slots.
- **Goods:** **Gears**, made from Metal, for modules.
- **Other modes:** modules fit factories and carts too.
- **Weak to:** early attacks, and enemies who steal empty machines.
- **Heroes:**
  - **Professor Pim Sprocket**, an inventor.
    - **P, Field Notes:** swapping modules near him is instant.
    - **1, Prototype:** drops a random module, chosen from three shown in advance.
    - **2, Recall Lever:** pulls one Contraption back to him from anywhere.
  - **Tilda Tock**, in a clockwork ballgown.
    - **P, Wound Tight:** builds up energy while standing still and spends it on speed.
    - **1, Pirouette:** spins through enemies, turning shots aside.
    - **2, Wind-Up Army:** releases small clockwork mice that run at the nearest buildings.

### 14. Gorrakai (Orcs)

![Gorrakai concept models and ability icons](concept-art/cards/gorrakai.png)

A promise shouted in front of witnesses is the only kind that counts.

- **Rule:** at the Moot Stone the player picks one of three **Oaths**, such as "destroy a building in two minutes" or "lose nobody for one minute". **Everyone can see it.** Keeping it pays **Glory**. Breaking it weakens the orcs for a while. Fighters Retrain for free, and only Glory makes them elite.
- **Fighters:** *Cleaver*, melee, faster when wounded. *Drummer*, no weapon, strengthens those around it.
- **Goods:** **Glory**, which can't be gathered, only earned.
- **Other modes:** Oaths about profit, deliveries or exploring.
- **Weak to:** enemies who read the Oath and stop it.
- **Heroes:**
  - **Warmother Ursha**, a bruiser.
    - **P, Witness Me:** earns Glory for every enemy she defeats herself.
    - **1, Challenge:** she and one enemy Unit can only attack each other for a few seconds.
    - **2, Bloodroar:** nearby orcs can't die for a moment. They stop at one health.
  - **Skarn One-Drum**, a war musician.
    - **P, Rhythm:** each different ability used in a row makes the next stronger.
    - **1, War Beat:** nearby orcs attack faster while he keeps drumming. He can't attack.
    - **2, Break the Beat:** knocks enemies back and puts their abilities out of use briefly.

### 15. Blackquill (Crows)

![Blackquill concept models and ability icons](concept-art/cards/blackquill.png)

Officially, a shipping company.

- **Rule:** *Pilferers* **steal Goods** from enemy Resource Stations and factories and carry them home. The victim sees what is missing, and gets it back by killing the thief on the way. Some of the Blackquill's best buildings need Goods that only another Faction makes.
- **Fighters:** *Pilferer*, fast and weak. *Hookblade*, melee, takes a little of the target's Magazine with each hit.
- **Goods:** **Shinies**, a wild card that stands in for any foreign Good.
- **Other modes:** one of the best fits for Short Economy: intercept, resell, blackmail.
- **Weak to:** guarded Stations and an enemy who keeps the Stockpile empty.
- **Heroes:**
  - **Captain Jackdaw Finch**, a swashbuckler.
    - **P, Light Fingers:** each hit steals a bit of what the target's Side has most of.
    - **1, Grapple:** swings to a building or Cliff edge in sight.
    - **2, Everything Not Nailed Down:** an enemy building stops working while its parts are carried off. It must be repaired.
  - **Madam Corvina**, a fence and spy.
    - **P, Informants:** sees the Stockpile of any Side whose building is in her sight.
    - **1, Counterfeit:** plants fake Goods in an enemy factory, so its next batch is worthless.
    - **2, Murder of Crows:** a flock that follows her orders to a spot, giving sight and pestering enemies.

### 16. Gilded Mire (Toads)

![Gilded Mire concept models and ability icons](concept-art/cards/gilded.png)

Everything has a price, and they know what it was yesterday.

- **Rule:** toads don't fight. They hire **Mercenaries** with **Coin** from a changing board that every player can see. Contracts run out, and the toads can extend them, let them go or be outbid by an enemy with Coin of its own.
- **Fighters:** Mercenaries based on other Factions' basic Combat units, plus the *Bailiff*, a toad bodyguard for buildings.
- **Goods:** **Coin**, minted from any Good. The rate drops for what they sell most.
- **Other modes:** the natural Short Economy Faction. In Long matches they run trade posts for everyone.
- **Weak to:** a long siege. With no income, the army walks off.
- **Heroes:**
  - **Baron Bogsworth**, carried on a chair.
    - **P, Interest:** a share of the Coin in the Stockpile is added at intervals.
    - **1, Hostile Offer:** bribes one enemy Unit to stand aside for a while. Costs Coin according to its worth.
    - **2, Golden Rain:** throws Coin on the ground. Whoever picks it up keeps it, and enemy Units nearby stop to do so.
  - **Lady Croakwell**, a duellist and debt collector.
    - **P, Bounty:** marks one enemy at a time. Killing it pays Coin.
    - **1, Tongue Lash:** pulls herself to a target, or a small target to her.
    - **2, Foreclose:** an enemy building already badly damaged becomes hers, for a price.

### 17. Aeonshell (Tortoises)

![Aeonshell concept models and ability icons](concept-art/cards/aeonshell.png)

They live for a thousand years, so a loan is nothing.

- **Rule:** they can order anything **before they can afford it**. The Goods become **Debt**, and income pays it off first. Too much Debt freezes production until it is under control. They start strong and must not lose what they borrowed for.
- **Fighters:** *Shellguard*, pulls in to become a small wall. *Hourglass Keeper*, ranged, slows the time of its target.
- **Goods:** **Sand**, made from Ore, for slowing and speeding up time.
- **Other modes:** they sell promises of future deliveries, and rivals can buy up their Debt.
- **Weak to:** hitting their economy just after a large loan.
- **Heroes:**
  - **Elder Mossback**, a living fortress.
    - **P, Long View:** damage to him is spread over several seconds, and healing can catch up with it.
    - **1, Withdraw:** hides in his shell with nearby friendly Units. Nothing gets in or out.
    - **2, Yesterday:** a building is put back to the health it had a while ago.
  - **Tempest Tock-Tock**, a very fast tortoise.
    - **P, Borrowed Time:** her abilities can be cast again before they are ready, but the wait then doubles.
    - **1, Rewind:** goes back to where she was a few seconds ago, with the health she had then.
    - **2, Slow Hour:** a dome in which every shot and every Unit crawls.

### 18. Cinderhoard (Kobolds)

![Cinderhoard concept models and ability icons](concept-art/cards/cinderhoard.png)

They serve a sleeping dragon. It is very important that it stays asleep, mostly.

- **Rule:** Goods **not spent** in the Stockpile form the **Hoard**. The bigger it is, the stronger every kobold gets, so each purchase is a choice between more Units and better ones. The Hoard is visible at the HQ and shows enemies how strong they are.
- **Fighters:** *Spearling*, cheap melee. *Ember Priest*, throws fire at range.
- **Goods:** **Embers**, made from Wood and Crystal, for fire.
- **Other modes:** they can corner a Good by refusing to sell it.
- **Weak to:** early game, thieves, and being forced to spend.
- **Heroes:**
  - **Vexarra, the Waking Dream**, a young dragon and possibly the reason for the shortages.
    - **P, Greed:** her size and health follow the Hoard.
    - **1, Dragonfire:** a line of flame that keeps burning on the ground.
    - **2, Take Wing:** flies to a spot in sight, ignoring Cliffs, and lands heavily.
  - **Skitch the Taxman**, the kobold who counts it.
    - **P, Audit:** kobolds near him cost less.
    - **1, Trapwork:** lays a hidden trap of pits and spikes.
    - **2, For the Hoard!:** spends a chosen share of the Hoard at once to shield all kobolds in sight.

### 19. Rimefolk (Penguins)

![Rimefolk concept models and ability icons](concept-art/cards/rimefolk.png)

A disciplined army that waddles.

- **Rule:** penguins **huddle**. Each one nearby makes the others tougher, up to a limit. Alone they are among the weakest Units in the game. Their buildings freeze the ground, and penguins slide on the ice while others slip.
- **Fighters:** *Halberdier*, melee with a long reach, made for the block. *Snowballer*, short range, its hits add up to a freeze.
- **Goods:** **Ice**, free to make and slowly melting in the Stockpile.
- **Other modes:** they thrive in cold storms and preserve food for trade.
- **Weak to:** area damage, and anything that scatters them.
- **Heroes:**
  - **Emperor Augustin**, a calm centre.
    - **P, Imperial Stance:** counts as five penguins in a huddle.
    - **1, Close Ranks:** pulls all nearby penguins into a tight block.
    - **2, Icebreaker:** a crack runs along the ground, shattering frozen enemies for extra damage.
  - **Pip Snowdrift**, a scout on her belly.
    - **P, Belly Slide:** faster downhill and on ice, and hits what she runs into.
    - **1, Ice Lane:** draws a slide that friendly Units can use.
    - **2, Whiteout:** a small blizzard that cuts sight for everyone inside.

### 20. Pyrekin (Living flame)

![Pyrekin concept models and ability icons](concept-art/cards/pyrekin.png)

Live fast, leave ash.

- **Rule:** every Unit **burns down** over time and must be fed Wood or fight to stay alive: damage dealt feeds the flame. They arrive quickly and in numbers. Wood Deposits and wooden buildings they attack catch **fire**, which spreads to what stands close.
- **Fighters:** *Spark*, fast and short-lived. *Furnace*, slow, eats Wood for power.
- **Goods:** **Ash**, left where flame dies. It is their building material.
- **Other modes:** the best refining of any Faction, and the worst neighbour.
- **Weak to:** patience, rain and retreat. The Mineral Planet needs another fuel, such as gas vents.
- **Heroes:**
  - **Ashka Neverout**, a duellist.
    - **P, Rekindle:** dies into an ember. If nobody stamps it out, she returns after a few seconds.
    - **1, Flashover:** dashes through enemies and sets them alight.
    - **2, Backdraft:** draws in all fire nearby to heal, then lets it go in a blast.
  - **Old Hearth**, the first campfire.
    - **P, Warmth:** friendly flames near him don't burn down.
    - **1, Pass the Torch:** gives his own health to others.
    - **2, Firebreak:** a line of fire no Unit crosses unharmed.

### 21. Gelatinate (Slimes)

![Gelatinate concept models and ability icons](concept-art/cards/gelatinate.png)

Friendly, flexible and faintly acidic.

- **Rule:** there is no Barracks. A slime **eats a Good** to change its job, anywhere: Ore makes it armoured, Crystal makes it shoot, Wood makes it a builder. When it dies it **splits** into two small plain slimes that can grow again.
- **Fighters:** *Ironslime* and *Glimmerslime*, both from the same base slime.
- **Goods:** Raw resources only. Nothing is refined.
- **Other modes:** they can swallow Goods and carry them inside. They turn waste into resources.
- **Weak to:** area damage that clears the small ones, and running out of a single Raw resource.
- **Heroes:**
  - **Big Glorp**, a very large slime.
    - **P, Room for One More:** holds a few friendly Units inside and lets them out on death.
    - **1, Swallow:** eats a small enemy Unit and spits it out somewhere else.
    - **2, Splat:** jumps and flattens, leaving a sticky puddle.
  - **Duchess Aspic**, a slime in a crown who insists on manners.
    - **P, Refined Palate:** copies a trait from the last Good she ate and gives it to slimes nearby.
    - **1, Dissolve:** acid that removes armour and shields.
    - **2, Unmould:** splits into four, each able to fight. They join again where she chooses.

### 22. Silkbound (Spiders)

![Silkbound concept models and ability icons](concept-art/cards/silkbound.png)

Everyone is welcome in the parlour.

- **Rule:** they build **Spindles**, and any two within reach are joined by a **Cable**. Spiders ordered onto a Cable glide along it in a straight line, over buildings and Cliffs. Everyone can see them and shoot at them on the way. Enemies who walk under a Cable are revealed. Destroy a Spindle and whoever is on its Cables falls.
- **Fighters:** *Snarer*, ranged, holds a target in place. *Fangblade*, melee, much stronger against held targets.
- **Goods:** **Silk**, produced by spiders with no Deposit needed, for Cables and webs.
- **Other modes:** Cables are cable cars for Goods, over any terrain. Silk sells well.
- **Weak to:** ranged fighters below a busy Cable, and raids on a Spindle in the middle of the network.
- **Heroes:**
  - **Matriarch Velisse**, a controller.
    - **P, Every Thread:** feels every enemy who touches silk, anywhere.
    - **1, Grand Web:** covers an area in web that slows enemies until it is burned or cut.
    - **2, Reel In:** pulls everyone caught in web toward her.
  - **Dapper Longlegs**, a gentleman assassin.
    - **P, Eight-Step:** walks over other Units and is never blocked by them.
    - **1, Zipline:** throws up a temporary Spindle at a spot in sight, joined to the nearest one.
    - **2, Gift Wrap:** cocoons a wounded enemy. It is out of the fight until its friends free it.

### 23. Nine Courts (Cats)

![Nine Courts concept models and ability icons](concept-art/cards/ninecourts.png)

Loyal to nobody, on time for dinner.

- **Rule:** the Side shares **nine Lives**. When a fighter dies it returns at the HQ and uses one up. The player chooses which kinds of Unit may use them. Lives come back slowly, and only while the cats have the Side's HQ in good health. Idle cats **nap**, and a rested cat's first attack is much stronger.
- **Fighters:** *Prowler*, melee, unseen until it strikes. *Yowler*, ranged, frightens Units away.
- **Goods:** **Cream**, a luxury that makes naps shorter.
- **Other modes:** they earn by being liked: other Sides' buildings with a cat in them work better, and pay for it.
- **Weak to:** steady pressure that leaves no time to nap and runs the Lives down.
- **Heroes:**
  - **Lord Whiskerton the Ninth**, a duellist.
    - **P, Lands on Feet:** a hit that would kill him sends him a short way off instead. Works once per long pause.
    - **1, Pounce:** leaps on a target and holds it down.
    - **2, Knock It Off the Table:** shoves one Unit far away. If it goes over a Cliff, it takes fall damage.
  - **Granny Marmalade**, a fortune teller.
    - **P, Tenth Life:** Lives return faster while she naps.
    - **1, Black Cat:** curses an area. Enemy shots in it often miss.
    - **2, Curiosity:** shows a place in the fog and draws the nearest enemy Unit to look at it.

### 24. Masquerade (Mimics)

![Masquerade concept models and ability icons](concept-art/cards/masquerade.png)

You have met one. You thought it was a chest.

- **Rule:** their Units can **disguise** themselves as a Deposit, a Worker or a building of any Side. Enemies see the disguise, and it breaks when they act or when someone comes too close. Their buildings can look like other buildings, so scouting them is unreliable.
- **Fighters:** *Lurker*, melee, a strong ambush. *Understudy*, weak, copies the attack of the last enemy it touched.
- **Goods:** **Masks**, one per disguise.
- **Other modes:** false prices, false shortages and buildings under another name.
- **Weak to:** careful scouting and fighting in the open.
- **Note:** LAN Guests are only sent MatchViews, so a disguise can be applied by the Host and can't be seen through by a modified client.
- **Heroes:**
  - **The Impresario**, a stage magician.
    - **P, Encore:** the first Unit to break a disguise near him gets it back at once.
    - **1, Switcheroo:** swaps two Units' places, friend or enemy.
    - **2, House of Mirrors:** each friendly Unit nearby gets a copy that does no damage.
  - **Nobody**, who might be anyone.
    - **P, Familiar Face:** Turrets don't shoot at Nobody until it attacks.
    - **1, Steal Face:** turns into an enemy Unit or Hero in sight and can use one of its abilities.
    - **2, Paranoia:** enemy Units in an area can no longer tell friend from foe and stop following Orders briefly.

### 25. Ratline Union (Rats)

![Ratline Union concept models and ability icons](concept-art/cards/ratline.png)

Eight-hour shifts, forty-hour weeks and a train every two minutes.

- **Rule:** they build **Halts**, joined in the order the player chooses. A **train leaves on the whistle**, at a fixed interval, and carries every waiting Unit to the next Halt at great speed. The timetable is visible to all. Factories beside a Halt work faster just after a train has called. The rails are only drawn on the ground, so anyone can walk across them.
- **Fighters:** *Picket*, melee in groups with a spiked sign. *Gun Car*, a wagon with heavy range that rides back and forth on one line.
- **Goods:** **Coal**, from Wood, for the trains.
- **Other modes:** the logistics Faction for Long matches, and it can sell transport to others. In Short Economy it can go on strike to freeze a market.
- **Weak to:** enemies who can read a timetable. Destroying a Halt closes the line on both sides of it.
- **Heroes:**
  - **Conductor Marguerite Squeak**, always on time.
    - **P, Express Service:** Units leaving a train near her are faster for a moment.
    - **1, All Aboard:** a ghost train crosses the Map in a line, picks up friendly Units and drops them at the end.
    - **2, Emergency Brake:** stops every Unit in an area.
  - **Big Tony Threetails**, a union leader.
    - **P, Solidarity:** damage to nearby rats is shared between them.
    - **1, Strike!:** enemy buildings nearby stop working while he stands there.
    - **2, Tunnel Crew:** rats come up from the ground around a target.

### 26. Tempestari (Storm djinn)

![Tempestari concept models and ability icons](concept-art/cards/tempestari.png)

They don't check the forecast. They write it.

- **Rule:** they make and steer **Storm Clouds** that drift over the Map. The player sets the wind for all of them at once. A cloud charges the djinn and their buildings under it, and rains, strikes or blinds others. Djinn are weak without a cloud above.
- **Fighters:** *Gust*, melee, pushes enemies. *Arcer*, lightning that jumps between targets, stronger in rain.
- **Goods:** **Charge**, collected by Lightning Rods under a cloud. It fades with time.
- **Other modes:** natural storms help them instead of hurting. They sell good weather to rivals, or its absence.
- **Weak to:** attacks where the clouds aren't, and forcing them to choose one direction.
- **Heroes:**
  - **Zephyrine of the Open Sky**, a wind dancer.
    - **P, Eye of the Storm:** has a small cloud of her own.
    - **1, Gale:** pushes all Units and shots in one direction.
    - **2, Updraft:** lifts a Unit into the air. It can't act or be hit.
  - **Thunder-Uncle Bazhir**, an enormous, cheerful storm.
    - **P, Static:** every few attacks, lightning strikes the target.
    - **1, Call Down:** a delayed bolt on a marked spot, stronger under a cloud.
    - **2, Bottle Me:** retreats into his lamp, which a friendly Unit can carry and open elsewhere.

### 27. Athenaeum (Owls)

![Athenaeum concept models and ability icons](concept-art/cards/athenaeum.png)

There will be a test.

- **Rule:** they start with a small roster. *Scribes* **study** enemy buildings and Units from a safe distance, and the Side learns to make its own version of them. What they learn depends on who they face, so each match is different. The library holds only a few designs at once.
- **Fighters:** *Quillguard*, simple range. *Lecturer*, makes enemies near it slower and sleepier.
- **Goods:** **Ink**, made from Wood, for studying and copying.
- **Other modes:** they lead research and can license copies back to their inventors.
- **Weak to:** denied sight, and mirror matches with nothing to learn. A mirror needs a set of basic designs.
- **Heroes:**
  - **Headmistress Strixelle**, strict.
    - **P, Take Notes:** studying near her goes faster.
    - **1, Silence in the Library:** no abilities or shooting in an area.
    - **2, Detention:** locks one Unit in a cage of light.
  - **Hoot the Unready**, a student who read ahead.
    - **P, Cramming:** each ability an enemy Hero casts in sight charges his next one.
    - **1, Copy Homework:** casts a weaker version of the last ability an enemy Hero used nearby.
    - **2, Paper Storm:** loose pages that hide friendly Units and cut enemies.

### 28. Nullborn (Void beings)

![Nullborn concept models and ability icons](concept-art/cards/nullborn.png)

They aren't angry. They're hungry.

- **Rule:** they have no Resource Stations. They **devour** a Deposit whole for a large, quick gain, and a **Rift** stays where it stood. Nullborn can step into one Rift and out of another. Everyone else can walk over a Rift, but it slowly drains them. The longer the match runs, the more of the Map is theirs, and the less there is to eat.
- **Fighters:** *Maw*, melee, heals by eating what it kills. *Lacuna*, ranged, its shots ignore shields and High ground.
- **Goods:** **Void**, from everything they devour. It buys everything.
- **Other modes:** they create scarcity and profit from it.
- **Weak to:** long matches, because they run out of food first.
- **Technical:** a Rift is an area on the ground, not a hole. A used-up Deposit already disappears today, so nothing about pathfinding changes.
- **Units:** warped in through Rifts and paid for with Void. No Housing.
- **Heroes:**
  - **The Unmaker**, a slow catastrophe.
    - **P, Event Horizon:** enemy Units close to it are slowly drawn in.
    - **1, Erase:** removes one ordinary Unit or small building for a few seconds. It then returns.
    - **2, Collapse:** pulls everything in an area to one point, then blasts it outward.
  - **Little Nothing**, a child-shaped hole in the world.
    - **P, Not There:** every few seconds, the next hit misses.
    - **1, Blink:** jumps a short way, leaving a small temporary Rift.
    - **2, Imaginary Friend:** a copy of the strongest enemy Unit nearby, made of void, that fights for it.

### 29. Larderfolk (Halflings)

![Larderfolk concept models and ability icons](concept-art/cards/larderfolk.png)

An army marches on its stomach. Theirs has seven meals a day.

- **Rule:** every few minutes there is a **Feast**, and the player chooses the menu ahead of time. The meal gives the whole Side a bonus until the next one: *Honey Cakes* for speed, *Stew* for toughness, *Pepper Pie* for damage. Better ingredients make a better Feast. A missed Feast makes everyone sulk.
- **Fighters:** *Panguard*, melee with a pan that knocks shots away. *Slinger*, long range, best from behind hedges.
- **Goods:** **Meals**, cooked from berries on the Forest World and strange minerals on the Mineral Planet.
- **Other modes:** the strongest food economy. They keep other Factions fed at a price.
- **Weak to:** attacks timed just before a Feast, and raids on the kitchen.
- **Heroes:**
  - **Chef Odo Butterbarrow**, with a cauldron on his back.
    - **P, Second Breakfast:** Units near him keep the previous Feast's bonus too.
    - **1, Soup's On:** sets down a cauldron that heals those who come to it, a limited number of times.
    - **2, Boiling Over:** tips the cauldron. A burning hot flood rolls forward.
  - **Rosie Underhedge**, a poacher.
    - **P, Nobody Notices:** can't be seen while she isn't attacking and no enemy is close.
    - **1, Snare:** hidden trap that hangs a Unit upside down.
    - **2, Set the Dogs On:** releases three hounds that chase a target through the fog.

### 30. Thistledown (Rabbits)

![Thistledown concept models and ability icons](concept-art/cards/thistledown.png)

There were two of them this morning.

- **Rule:** arrivals speed up with **how many rabbits there already are**, up to a very high cap. Leave them alone and they flood the Map. Reduce them early and they take ages to recover. **Warrens** are linked burrows that hold many rabbits safely out of sight.
- **Fighters:** *Thumper*, melee that kicks targets back. *Dandelion Scout*, a ranged seed blower with long sight.
- **Goods:** **Clover**, grown on any free ground, sets how fast they multiply.
- **Other modes:** endless labour and a constant need for food. Workers can be lent to others.
- **Weak to:** early harassment and area damage.
- **Heroes:**
  - **General Clover Longstride**, a runner.
    - **P, Head of the Pack:** gains a little power for every rabbit close by.
    - **1, Zigzag:** dodges all shots for a moment while running.
    - **2, The Great Hop:** all rabbits nearby jump together over a Cliff or Obstacle.
  - **Hazelnut the Dread**, small, white and terrible.
    - **P, Harmless:** enemies don't attack her by themselves until she attacks.
    - **1, Go for the Throat:** leaps on a target. If it dies, she can leap again at once.
    - **2, Down the Hole:** opens a burrow to the nearest Warren for a few seconds. Enemies who step in come out there too.

---

## Ten that ignore the living baseline

The Unresting and the Nullborn were worth more than the rule they broke, so these ten start from breaking it. None of them has people who arrive, live in Housing and Retrain. Each replaces that with something of its own.

### 31. Kilnborn (Clay golems)

![Kilnborn concept models and ability icons](concept-art/cards/kilnborn.png)

Nobody dies. They are only between shapes.

- **Rule:** the Side has a **fixed amount of Clay** and never gets much more. Any Unit can walk back into a Kiln and return its full Clay, to be cast as something else. A broken golem leaves its Clay on the ground, and either side can pick it up. The match is a fight over one shared pile.
- **Fighters:** *Brickfist*, slow melee. *Potshot*, throws pieces of itself and gets smaller.
- **Goods:** **Clay** for bodies, Wood to fire the Kilns. Fired golems are tougher but give back only half their Clay.
- **Other modes:** the whole workforce can change profession overnight.
- **Weak to:** losing a battle and the ground it was fought on.
- **Heroes:**
  - **Mother Terracotta**, who made the first ones.
    - **P, Gather the Pieces:** Clay nearby rolls toward her by itself.
    - **1, Recast:** turns a friendly golem into another kind on the spot.
    - **2, Wet Clay:** softens the ground, so everyone in the area sinks and slows.
  - **Crackle**, repaired many times with gold.
    - **P, Golden Seams:** each time he is broken and recast, he comes back a little stronger.
    - **1, Hot from the Kiln:** glows with heat, burning enemies who touch him.
    - **2, Throw an Arm:** his arm flies out, holds an enemy and crawls back.

### 32. The Lingering (Ghosts)

![The Lingering concept models and ability icons](concept-art/cards/lingering.png)

They have no bodies, so they use yours.

- **Rule:** a **Ghost** can't fight or carry. It **possesses** things: a tree becomes a walking brute, a boulder rolls, a wreck gets up, an abandoned building fires its own bricks. The Map is their roster, and what they can field depends on where they stand. When the body breaks, the Ghost floats free.
- **Fighters:** whatever they possess. The Wood body is quick, the Ore body is tough and the Crystal body shoots.
- **Goods:** **Dread**, earned when enemies are near something haunted. It calls new Ghosts.
- **Other modes:** a haunted factory works at night without a crew. Rivals' haunted buildings lose value.
- **Weak to:** clearing Deposits and wrecks before they get there, and open, empty ground.
- **Heroes:**
  - **The Lady in the Lamp**, a gentle light in the wrong place.
    - **P, Follow Me:** enemy Units that see her drift slightly toward her.
    - **1, Move In:** possesses an enemy building. It stops working for its owner until she is driven out.
    - **2, Lights Out:** all enemy sight in an area goes dark.
  - **Old Clatter**, a poltergeist.
    - **P, Pile of Things:** wrecks nearby stick to him as armour.
    - **1, Fling:** throws a Deposit's worth of rubble at a spot.
    - **2, Slam the Doors:** nobody can enter or leave buildings in the area.

### 33. Somnari (Living dreams)

![Somnari concept models and ability icons](concept-art/cards/somnari.png)

Please don't wake the Sleeper.

- **Rule:** one **Sleeper** lies in the HQ and dreams the army. Dreams cost nothing and appear anywhere the Side has sight, but **fade** after a while. The player chooses how **deep** to sleep. Deeper means stronger dreams, a blurrier view of the Map and a slower awakening. Hitting the HQ wakes the Sleeper, and every dream vanishes for a moment.
- **Fighters:** *Daydream*, quick and fragile. *Nightmare*, large, and stronger against Units that are alone.
- **Goods:** **Sleep**, which builds up in quiet and is lost to noise near the HQ. Buildings are real and cost normal Goods.
- **Other modes:** they sell inspiration that speeds up research, and give rivals bad nights.
- **Weak to:** one raider who reaches the bedroom.
- **Heroes:**
  - **The Lullaby**, a voice with a shape.
    - **P, Hush Now:** dreams near it don't fade.
    - **1, Drowsy:** enemy Units in an area slow down and then fall asleep. Damage wakes them.
    - **2, Dream Again:** the last few dreams to vanish nearby come back.
  - **The Thing Under the Bed**, exactly what it sounds like.
    - **P, Don't Look:** grows stronger while no enemy has it in sight.
    - **1, Grab:** pulls a Unit beneath the nearest building and holds it.
    - **2, Everyone's Fear:** each enemy in an area sees a different monster and runs from it.

### 34. Greyfall (Nanite swarm)

![Greyfall concept models and ability icons](concept-art/cards/greyfall.png)

It has considered your proposal and would like to be your house.

- **Rule:** Units and buildings are **the same material**. Any building can dissolve into fighters in seconds, and fighters can pour together into any building. **Mass** is health, money and population in one number. An undefended base can become an army, and then there is no base.
- **Fighters:** *Shardling*, small and fast. *Colossus*, made by many Shardlings joining together.
- **Goods:** only **Mass**. The swarm grinds any Raw resource into it.
- **Other modes:** factories change product instantly, following the market.
- **Weak to:** being hit mid-change, when it is soft, and losing Mass early.
- **Compared with the Clankers:** they are rigid and predictable. This is a machine Faction that is neither.
- **Heroes:**
  - **Consensus**, a face the swarm puts on to talk.
    - **P, Quorum:** changing shape is faster near it.
    - **1, Reshape:** becomes a wall, a Turret or a pair of linked gates for a while.
    - **2, Motion Carried:** all swarm Units nearby merge into one large body, then part again.
  - **Dissent**, the part that disagreed.
    - **P, Minority Report:** gets stronger the further it is from other friendly Units.
    - **1, Disassemble:** eats away at a building and turns the damage into Mass.
    - **2, Fork:** splits into two equal copies. The player picks which one stays.

### 35. The Gambit (Living chess pieces)

![The Gambit concept models and ability icons](concept-art/cards/gambit.png)

The game began before you sat down.

- **Rule:** they start with **sixteen pieces**, and nothing makes more. The only way to grow is **promotion**: a Pawn that reaches the enemy's half of the Map and survives there becomes a stronger piece. Each kind moves and attacks in its own pattern. Losing a piece on purpose gives **Tempo**, which makes the rest act faster.
- **Fighters:** *Pawns*, who also gather and build. *Knight*, leaps over Units. *Bishop*, ranged along diagonals. *Rook*, a walking tower.
- **Goods:** normal Goods for buildings only. Some buildings strengthen one kind of piece.
- **Other modes:** each piece is a specialist manager, and there are never enough.
- **Weak to:** a war of attrition. Every loss is permanent.
- **Heroes:**
  - **The Black Queen**, who goes where she likes.
    - **P, Every Direction:** isn't slowed by turning, crowds or terrain.
    - **1, Check:** marks an enemy Hero or HQ. Its Side gets a warning, and every piece hurts the target more.
    - **2, Exchange:** gives up a nearby piece to destroy one ordinary enemy Unit.
  - **The King's Fool**, a piece from another set.
    - **P, House Rules:** borrows the attack pattern of the nearest friendly piece.
    - **1, Castle:** swaps places with any friendly building, which arrives where he stood.
    - **2, Flip the Board:** throws all Units in an area to random but survivable places.

### 36. Fablefolk (Living stories)

![Fablefolk concept models and ability icons](concept-art/cards/fablefolk.png)

Once upon a time there was an army. It gets worse.

- **Rule:** the match is a story in **three Acts**, and each Act **replaces the whole roster**. *Once Upon a Time* has builders and gatherers. *The Dark Wood* has tricksters and beasts. *The End* has giants and knights but no more economy. The player decides when to turn the page and can never turn back.
- **Fighters:** *Woodcutter* (I), *Big Bad Wolf* (II), *Knight in Armour* (III). Units from an earlier Act grow into a role in the next.
- **Goods:** **Ink**, made from Wood. Turning a page costs more the sooner it is done.
- **Other modes:** each Act is good at a different part of the economy.
- **Weak to:** an enemy who knows which Act you are in, and outlasting the third.
- **Heroes:**
  - **The Narrator**, a book with legs and a strong opinion.
    - **P, Foreshadowing:** shows where enemy Units in sight have been ordered to go.
    - **1, Meanwhile:** moves a group of friendly Units to another friendly group.
    - **2, But It Was Not So:** undoes the last few seconds of damage in an area, for everyone.
  - **Red**, who has met the wolf and won.
    - **P, All Grown Up:** has a different basic attack in each Act: basket, axe, crossbow.
    - **1, Off the Path:** disappears and leaves a false trail.
    - **2, What Big Teeth:** calls the wolf, who bites and holds her target.

### 37. The Monoliths (One creature in two bodies)

![The Monoliths concept models and ability icons](concept-art/cards/monoliths.png)

One of them walks. One of them waits. They share a heartbeat.

This is the reworked Behemoth, built on your idea of two Monoliths. It isn't final, so two other versions are below.

- **Rule:** the Side has two giant bodies instead of an army and a base. **The Cradle** stands still. It is the HQ, and all other buildings are **organs** grown in a few fixed places on it. **The Strider** walks and fights. **Each organ on the Cradle also changes the Strider:** a stomach lets it eat Deposits, an eye gives it range, a spine gives it armour. The two share their health, and the player decides which way it flows. Healing one hurts the other.
- **Fighters:** the Strider, and *Antibodies*, small creatures that gather food, build organs and protect whichever body they are near.
- **Goods:** **Biomass**, from Deposits eaten by the Strider or brought in by Antibodies.
- **Other modes:** in Long matches the Strider is the caravan. In Short Economy it carries no weapons and simply eats what rivals wanted.
- **Weak to:** attacks on both bodies at once. If the Strider dies, it regrows slowly from the Cradle. If the Cradle dies, the Side is Defeated.
- **Technical:** nothing on the Build grid moves. The Strider's body is high above the ground on thin legs, so other Units walk beneath it. For pathfinding it is an ordinary Unit no wider than half a cell, and the legs are only drawn. Small Units need to ignore it when they avoid each other.
- **Heroes:**
  - **The Rider**, who claims to be in charge.
    - **P, Good Beast:** the Strider walks and turns faster while the Rider is close to it.
    - **1, Goad:** the Strider lashes out at once at a chosen spot within its reach.
    - **2, Outgrowth:** plants a copy of one of the Cradle's organs in the ground for a while. An eye gives sight, a spine blocks the way and a stomach heals.
  - **The Hatchling**, their child, and nobody asked how.
    - **P, Imprint:** gets a small version of every organ on the Cradle.
    - **1, Cry for Help:** nearby Antibodies rush to it and fight harder.
    - **2, Tantrum:** stomps in a circle, harder the more it has been hurt.

**Other versions:**

- **One heart, two bodies:** both Monoliths can walk and both can be the base, but only one is **awake**. The other is stone, very hard to damage, and that one is the HQ. Moving the heart takes a few seconds. This is the simplest of the three and has the best surprise attacks, but it may feel like playing only half a Faction.
- **Two parents:** the Cradle is a separate creature that produces small monsters by itself, and the Strider can carry a few of them. This is the closest to a normal army and the least strange.

### 38. The Quiet Signal (A message that thinks)

![The Quiet Signal concept models and ability icons](concept-art/cards/signal.png)

You've already heard it. That was the first step.

- **Rule:** it builds very little. *Couriers* plant hidden **Relays** on other Sides' buildings. The victim loses nothing, but the Signal gets a **copy of what the building makes**: Goods from a factory, a hollow soldier from a Barracks. The better an enemy does, the better it does. Relays can be found and removed.
- **Fighters:** *Hollows*, weaker copies of the fighters its victims make.
- **Goods:** **Attention**, which grows with the number of Relays still hidden.
- **Other modes:** perfect for Short Economy. It profits from every rival and wants none of them to go bankrupt.
- **Weak to:** thorough searches, and an enemy who stops producing for a while.
- **Heroes:**
  - **Channel Zero**, a walking television.
    - **P, Now Showing:** nearby enemies are visible to the whole Team for a while afterwards.
    - **1, Static:** enemies in front can't cast abilities.
    - **2, Rerun:** repeats the last ability cast by any Hero in sight, from its own position.
  - **The Hum**, that nobody else seems to hear.
    - **P, Earworm:** the first enemy it hits carries a Relay home without knowing.
    - **1, Join In:** nearby enemy Units stop and hum along. The effect spreads once.
    - **2, Fade Out:** becomes pure sound: can't be hit, can't attack, passes through Units.

### 39. Afterimage (People stuck in a loop)

![Afterimage concept models and ability icons](concept-art/cards/afterimage.png)

They have fought this battle before. They're about to do it again.

- **Rule:** the player **records** a group of Units for up to a minute. From then on, **Echoes** of that group repeat those exact Orders in a loop while the real Units go and do something else. Good players build up layers: one loop gathers, one patrols, one attacks every sixty seconds. If the world has changed, the Echoes still do what they did.
- **Fighters:** *Repeater*, ranged and steady. *Relapse*, melee, does more damage to a target its own Echo has hit.
- **Goods:** **Moments**, made from Crystal. Each running loop uses some.
- **Other modes:** trade runs that never need another Order.
- **Weak to:** being predictable. A trap on the route of a loop works every time.
- **Technical:** Replays already record Orders, so the idea suits this engine. Echoes still need a rule for blocked paths and missing targets.
- **Heroes:**
  - **Yesterday's Anya**, who is one minute behind.
    - **P, Déjà Vu:** takes less damage from an enemy that has hit her before.
    - **1, Same Again:** her Echo repeats her last few seconds beside her.
    - **2, Out of Step:** moves the loops of nearby Echoes forward, so they strike at once.
  - **Tomorrow's Anya**, the same person, who knows how it ends.
    - **P, Saw That Coming:** the first shot of every fight misses her.
    - **1, Preview:** shows where nearby enemies will be in a few seconds if nothing changes.
    - **2, Paradox:** appears as she would be after the fight, at full health, and must take the damage back later.

### 40. The Registry (Demons)

![The Registry concept models and ability icons](concept-art/cards/registry.png)

Everything is permitted, provided you initial here, here and here.

- **Rule:** their strongest things aren't paid for with Goods but with **Pacts**, which are **permanent losses**. Give up the Minimap for a Pit Lord. Give up repairs for a second army. Give up seeing your own Units' health for free Turrets. The player picks each price from a short list, and enemies can read every signed Pact.
- **Fighters:** *Imp*, cheap and bought with Goods. *Pit Lord*, enormous and only available by Pact.
- **Goods:** **Signatures**, from defeated enemies. Enough of them buys back one clause.
- **Other modes:** they offer Pacts to rivals too: Goods now, something small and permanent in return.
- **Weak to:** enemies who play around what was given up, and long matches with too many Pacts.
- **Heroes:**
  - **Counsellor Malphas**, who has read all of it.
    - **P, Fine Print:** each signed Pact makes him stronger.
    - **1, Binding Clause:** ties two enemy Units together. What hurts one hurts the other.
    - **2, Loophole:** ignores one chosen Pact for a short time.
  - **Temptation**, who only ever asks.
    - **P, Easy Way Out:** enemies hurt near her can be healed by their owner at once, but then serve her for a few seconds.
    - **1, An Offer:** the enemy player chooses: this Unit is stunned, or its Side loses some Goods.
    - **2, Collect:** hits every enemy who has accepted something from her, wherever they are.

---

## Picking 18

The starred set contains the three you require (beavers, elves and dwarves), and the goblins named in the vision. I chose the other 14 so that each one attacks a different part of the game:

- **Terrain and movement:** Tailwrights, Underkarn, Silkbound, Windhoof
- **Economy and Goods:** Cinderhoard, Aeonshell, Blackquill, Snaggletooths, Combhold
- **Life and death of Units:** Unresting, Gelatinate, Brineguard
- **Positioning in fights:** Facetborn, Mycelate, Tempestari
- **Timing:** Sylvaen, Gorrakai, Larderfolk

**First reserves:** the Gilded Mire if Short Economy becomes a main mode, and the Ratline Union if Long matches do. Each is the Faction best suited to that mode.

**Swaps from 31 to 40:** the stars above are from the first round. I would now make these four swaps, which also takes the animals among the 18 from 6 to 4:

| In | Out | Why |
| --- | --- | --- |
| Afterimage | Aeonshell | A stranger and stronger use of time, and it suits an engine that records Orders |
| The Gambit | Combhold | Nothing else plays with an army that can't be replaced |
| Kilnborn | Gelatinate | Both change jobs freely, but fighting over spilled Clay gives battles more meaning |
| The Registry | Mycelate | Paying with rules instead of Goods is new and cheap to build |

**Overlaps to avoid:** picking both of a pair needs one of them to change.

- Aeonshell and Gilded Mire: both play with money over time.
- Combhold and Thistledown: both win by population growth.
- Gelatinate and Torrin: both change by eating a Raw resource.
- Mycelate and Silkbound: both are networks with links to cut.
- Blackquill and Masquerade: both are about deceit.
- Afterimage and Aeonshell: both are about time.
- Kilnborn, Greyfall and Gelatinate: all change Units freely.
- The Lingering and Unresting: both use what others leave behind.
- The Quiet Signal and Athenaeum: both copy the enemy.
- The Monoliths and Torrin: both have a few very large bodies instead of an army.
- Nullborn and Unresting: both feed on what is gone, and both can leave the living baseline.
- Underkarn, Silkbound and Tailwrights: all three move Units from one building to another. The dwarves are hidden and slow, the spiders fast and exposed, and the beavers limited to one Pond.

The stars include both Mycelate and Silkbound because one shares health and the other moves Units.

**Animals:** 13 of the 40 are animal folk, and 6 of the 18 starred. Too many could tilt the setting from science-fantasy to animal fable.

**Which to build first after v1:** the Snaggletooths, Cinderhoard and Gorrakai. All three are Low on new tech and feel very different from the Clankers and Elarans. The beavers and dwarves are certain too, and share one new system. See **Links** below.

## One system for five Factions: Links

Five of the reworked Factions can use the same new rule: *a Unit is ordered into one building or place, is off the Map or on a fixed line for a while, and comes out at another.* It never touches the pathfinder. Only the details differ:

| Faction | From and to | On the way |
| --- | --- | --- |
| Tailwrights | Lodges in one Pond | Hidden, short |
| Underkarn | A pair of Tunnel Gates | Hidden, slow |
| Silkbound | Spindles within reach | Visible, can be shot |
| Ratline Union | The next Halt | Visible, leaves on a timetable |
| Nullborn | Any two Rifts | Instant, then a pause |

Crews (#79) already need Units to go into buildings and come out again, so that work is a natural start.

## Questions these ideas raise

- **ADR 0017:** it says nearly every later Faction will be living. If several of 31 to 40 are picked, that sentence needs an update. Its main decision still holds: each rule is a choice in a Faction's data.
- **Two Heroes per Faction:** #80 plans one each for v1. With two, does the player choose before the match or during it?
- **Heroes in Short Economy:** it has no military combat, so most abilities here would do nothing. Either Heroes stay out of that mode or each gets an economic version.
- **Casting:** every Hero needs targeted abilities and waiting times between casts, and so do new Orders, Replays and the Bot (#80).
- **Moving Units by force:** pushes, pulls, throws and swaps appear in many of these. It is worth building once, as a shared rule.
