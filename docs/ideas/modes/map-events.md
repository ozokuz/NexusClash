# Map events and objectives

A Map event is a question asked to every Side at once, in public, with a clock. A barge is leaving. A dam is cracking. A very tall tree has stood up and is walking north. Everyone sees it, and everyone must decide what it is worth to them, because their Workers were busy with something else.

The most important idea of this section: **an event is won by giving something up, not by being big.** Rewards are the same size for everyone, the best events have two or three good answers, and it should often be right to let a rival have it. If every Side always runs for the event, the event has failed.

## How events work

The same machine runs events in both modes. What changes is the clock, the prizes, and whether anyone may bring an axe.

### Three moments: Rumour, Call, Close

Nothing important happens without a warning, and the warning is the same for everybody.

- **Rumour:** a mark on the Minimap and one line of text: where, and what kind (race, Goods, force, shared). Enough to move a few Workers. Not enough to be sure.
- **Call:** a horn, a column of smoke at the place, and a card at the edge of the screen. The card has four lines: what to do, what you get, what happens if nobody does it, and the time left. Click it and the camera goes there.
- **Close:** the horn again, and one line saying who did what. Names are always named.
- **What you can see:** the place itself, its clock and its score are visible through the Fog of war. Units around it are not. You know that a rival has loaded six crates. You don't know what is waiting behind the hill.
- **One at a time:** two Calls never overlap. A people's wish or a story from an earlier event may run in the background.

### How often

The last answer must be able to matter, and the first must not decide the match.

| | Short Economy | Long Combined |
| --- | --- | --- |
| First Call | After 4 minutes | In the Calm of the second Weather cycle |
| After that | One every 4 minutes | One per Weather cycle |
| In a whole match | 5 or 6 | 8 to 14 |
| Rumour | 45 seconds before the Call | During the Storm before it, when you have time to read |
| Time to answer | 2 to 4 minutes | The Calm, about 6 minutes. A few run longer and say so |
| Which kinds | 4 of the ten Short events, 1 world event | About half objectives, a quarter world events, and one chain in three steps |
| Peoples | They only appear as customers | Three settlements, there from the start |

Events live in the Calm, so a Side never has to answer an event and a Storm in the same minute. The exceptions are the ones where that is the point.

### Fair ground

A race is only a race if the start line is straight.

- **Event grounds:** the Map generator keeps about eight flat places free, each 8 x 8 cells with a wide way in. They look like old paved circles. Nobody can build on them, so nobody can block them, and everyone can learn them before the first Rumour.
- **1v1:** the ground must be equally far from both HQs, by walking distance and not in a straight line. If no ground fits, the event gets two copies, one near each Side.
- **FFA:** one ground near the centre, or one copy per neighbouring pair. A prize for first place always has a smaller one for second. Otherwise the two losers have only helped each other lose.
- **2v2:** distance counts from the nearer HQ of each Team. Partners add up their deliveries, but each pays from their own Stockpile. An event that needs *rivals* needs Sides from two Teams.
- **Dead ground:** when a Side is Defeated, events stop choosing places that only made sense for it.

### Not only for the leader

A leader has more Workers, so a leader wins more races. Five rules lean the other way, without ever handing anyone a gift for losing.

- **Flat prizes:** never "10% more". A crate of 12 Tools is a lot for a small Side and a nice surprise for a big one.
- **The price is attention:** most answers need Workers to stand somewhere for minutes. That costs most where every Worker is already earning.
- **The winner hears it last:** whoever won the last event gets no Rumour for the next one, only the Call. The others get their head start. It is a small handicap, it is easy to explain, and nobody would lose on purpose to avoid it.
- **Some events look for the biggest:** the [Road Eater](map-events.md#the-road-eater) eats the busiest road. The [cave](map-events.md#under-the-ground-the-cave-is-listening) punishes the loudest colony. [The Auditor](map-events.md#the-auditor) taxes the fullest Stockpile. Everybody knows who that is.
- **No knockout:** an event can cost you a building's worth. It never takes an HQ, a whole army or a majority of Shares.

### The white stones

Some Long events need enemies to stand next to each other. This is the tool that makes it possible.

- **What it is:** a ring of white stones on the ground. Inside it no Unit can attack or be attacked, and no shot goes in or out. The rule is the same for every Faction and Hero.
- **When it ends:** every ring has a clock that all can see, and most end 30 seconds after the event. The stones turn grey one by one.
- **Not a shelter:** a Unit that attacked in the last 20 seconds can't step inside. You can't run home into a truce.
- **Why it is fun:** nobody can be betrayed inside the ring. Everybody can count. The best moment of these events is when nine people with full crates all start to walk toward the edge at the same time.

### The deck and the Map seed

- **A deck, not dice:** before the match, the game shuffles a deck of cards that fit the mode, the environment and the Format. A match draws from the top. An event is never repeated in a match.
- **Read it before you play:** Match setup shows which 20 cards are in the deck, but not their order. You can plan for the Auditor without knowing when.
- **Repeatable:** the order, the places and every hidden fact (is the Heir real?) come from one number at the start, and use their own stream of random numbers. A Replay is exact, and a fight elsewhere never changes which event comes next.
- **The Map seed problem:** the Map seed is shown to players, so if it alone decided the deck, a patient person could look up the future. The game therefore draws a second number, the **Event seed**, when the match starts, and saves it in the Replay. It becomes visible when the match is over. A Host who wants the same story twice can type one in.

### Match settings

| Setting | Choices | Usual |
| --- | --- | --- |
| Events | Off, Rare, Normal, Restless | Normal |
| Kinds | Tick each: races, Goods, force, shared, world, peoples, chains | All that fit the mode |
| Prizes | Small, Normal, Large | Normal |
| Warning | Rumour and Call, or Call only | Rumour and Call |
| Event seed | Drawn, or typed in | Drawn |

As built, small prizes are half and large ones half as much again. That changes Goods, Credits and Renown an event pays, and what a promise or a sale there is worth. Claims, medals, new Deposits and the steps of a chain stay as they are.

If **Renown** is a Victory condition, peoples can't be turned off. Match setup has one choice for both: *Renown can win*, *Live here* or *None*.

Bots play events by the same rules. Every card carries a rough worth, a walking distance and a list of what it costs. A Bot compares these with what its Workers are doing now, and sometimes it should be wrong in the way a person is.

**As built:** a Bot reads the kind of a contest and what it gives, and never which event it is ([ADR 0047](../../adr/0047-bots-judge-chances-by-their-rules.md)). It goes to those that pay for the way and the work, and is home before the Storm. Among peoples it picks the one or two whose flag costs it least, fulfils their wishes in every cycle, and sends them an envoy once it can. When a rival is about to win by Renown, it attacks that rival first and tries to get its flags. One that likes to deceive puts stone into the machine when a rival waits for its answer and the event ends soon. It doesn't rob wagons, make false complaints or ask a people for shelter or a guide.

**As built:** peoples have a row of their own instead of a tick under *Kinds*. A chain is ticked as *Stories* and comes or stays away as a whole. A typed Event seed counts for one match, because everybody can read it when that match is over.

Built so far: the machine, all of these rows, and all ten Short Economy events ([ADR 0040](../../adr/0040-a-map-event-is-data-made-of-a-contest-and-effects.md), [ADR 0042](../../adr/0042-people-and-secrets-at-map-events.md)). What is written about those ten below is how they work now. The ten Long Combined objectives and the world events of the Forest and the Mineral planet are built too ([ADR 0044](../../adr/0044-map-events-in-open-country.md)), and so are the six neutral peoples and the three chains ([ADR 0046](../../adr/0046-a-people-is-wishes-and-gifts-and-a-story-outlives-its-owner.md)). Where they came out differently from the idea, their entry has a line *As built*.

## Short Economy events

There is no fighting here, so these are won by feet, nerve and arithmetic. Nothing can be attacked, and a Worker who is standing in the right place can't be pushed off it. A Worker carries 5 of a Good per trip, taken from your Stockpile at the nearest building of yours.

### The Long Barge

![A barge with three holds, one full, one half full, one empty](art/map-events/long_barge.webp)

A barge ties up at the jetty with three empty holds. Each hold wants one Good, and it isn't in the mood to wait.

- **Announced:** the Rumour names the jetty. The Call names the three Goods, for example Planks, Metal and Rations.
- **On the Map:** each hold takes 30. You see it fill up, crate by crate, in the colours of whoever brought them. The barge leaves after 3 minutes.
- **Win by:** delivering. The first 10 in a hold pay the market price. The next 10 pay double. The last 10 pay four times as much.
- **Reward:** Credits, when the barge leaves. A hold that isn't full pays the plain market price for everything in it.
- **If nobody answers:** the barge leaves with empty holds, and those three Goods cost a little more for a few minutes. Somebody else is hungry too.
- **The dilemma:** the early crates only make the late ones valuable. So everyone waits, the clock runs, and there isn't time for all those trips. In 1v1 you can load 20, stop, and dare your rival to take the good money. They will need you to have been serious.

### The Locked Crate

![A sealed crate on a gallows crane, with a scale, a smelling pipe and an ear trumpet](art/map-events/locked_crate.webp)

A sealed crate from a colony that no longer answers its letters. The auctioneer doesn't know what is in it and says so with great feeling.

- **Announced:** the Rumour shows the crane. At the Call, a Worker of yours or of your partner must be there for you to bid.
- **On the Map:** three ways to examine it: **weigh** it, **smell** it, or **listen** to it. A test takes 40 seconds, a Side does one at a time, and the time is enough for two.
- **Win by:** one hidden bid in Credits. The highest wins, and of equal bids the earlier one. **Every other bidder still pays half of what they offered**, but not the winner's partner. A bid of 0 takes yours back.
- **Reward:** the content, one of six from a list everybody can read. The best is 10 Engines. The worst is wet Rations, 20 of them. In between are 14 Instruments, 14 Clothes, 14 Medicine and 28 Glass.
- **If nobody answers:** the crate is opened anyway and the content is sold on the market all at once. The price of that Good falls hard.
- **The dilemma:** each test rules out half of the list. You can see which tests your rivals did, but not what they learned. If someone smelled it and walked away, was it the Rations, or do they want you to think of the Rations?

### The Surveyor's Stakes

![A surveyor with a tripod, a flag and a bundle of stakes](art/map-events/surveyor.webp)

A surveyor crosses the Map on foot and gives land away. She has five stakes and a train to catch.

- **Announced:** the Rumour draws her whole route, with five marks on it. The marks further along are on richer ground.
- **On the Map:** she walks at a Worker's pace. At each mark she plants a stake and waits 10 seconds.
- **Win by:** having a Worker at the stake when she plants it. That Worker stays and holds it until she has finished the whole route.
- **Reward:** the first three stakes are 1 free Claim each, the fourth 2 and the last 3. Several Sides that hold the same one share it. What can't be split is paid out at 100 Credits a Claim.
- **The last stake is fair for everyone.** Few Maps for three or four alone have such a place. There she goes round the places between neighbours instead, and every stake is worth 2.
- **If nobody answers:** unclaimed stakes are for sale at 120 Credits a Claim.
- **The dilemma:** a Worker can hold only one stake. Take the poor first one for sure, or stand at the last one with everybody else and get a quarter of a mountain? Sending five Workers gets you all of it, if nobody notices that your sawmill is empty.

### The Tender

A town over the hills needs 20 Rations, 10 Clothes and 5 Instruments, and needs them soon. It has asked for offers. It will regret the cheapest one, as towns do.

- **Announced:** the Rumour already names the Goods. Prices start to move at once, which tells you who is interested.
- **On the Map:** a clerk at a folding table. The offers are public and go down for one minute, each at least 3% below the last. The first may be at most half more than the Goods cost.
- **Win by:** asking for the *least* money. The lowest offer gets the job, and then 4 minutes to deliver all of it to the table.
- **Reward:** the price you asked for. If you are late you have your Goods back, but pay half that sum as a fine. When the winner is bought or out, the job is off.
- **If nobody answers:** the town buys at the market, and those three Goods stay expensive for 3 minutes.
- **The dilemma:** you can win a job you can't do. Every rival knows exactly what you must buy now, and may buy all the Clothes first. Sometimes the best offer is the one that makes a rival go lower.

### Half a Bridge

![Two Sides build a bridge toward a rich plateau, and a board shows who paid](art/map-events/half_a_bridge.webp)

Above a closed Ramp lies good High ground. In front of it lies half a bridge, and a man with a list of who has paid.

- **Where:** only on Maps with High ground, and only where a Ramp can be closed without shutting anybody in: no HQ lies above it, and another way up stays open. Of the ready-made Maps that is Highlands. Elsewhere it isn't in the deck.
- **Announced:** the half bridge is on the Map from the start. The Call says that work begins now.
- **On the Map:** it needs 40 Planks and 20 Metal. A board shows how much each Side gave. When it is full the bridge opens, for everyone.
- **Win by:** paying in, together, in any shares.
- **Reward:** for the rest of the match, every building up there pays 20 Credits at each settlement, split between the builders by the normal price of what they gave. Builders pay too, and get their part back. The Claims themselves go to whoever gets there first with the Credits.
- **If nobody answers:** the bridge stays half a bridge. The board stays open all match, beside later events, so someone may finish it later. Nobody gets back what they gave.
- **The dilemma:** every Plank you give is a Plank your rival didn't, and they are keeping their Credits for the Claims. But if you alone pay, you own the short way to good land. Watch who stops at 39.
- **Cost to build:** Medium. The Map has a passage that opens during the match. It is a Ramp with a door in it.

### The Auditor

![A tall auditor with ledgers on their back, a counting frame and a pair of scales](art/map-events/auditor.webp)

An official with a very long tape counts one Good, once, in every Stockpile. No appeal, no receipt.

- **Announced:** the Rumour says that the Auditor is coming. The Call names the Good and starts a clock of 2 minutes.
- **On the Map:** the Auditor walks between the HQs with a pair of scales. Everyone's Stockpile of that Good is public until the count.
- **Win by:** holding the least when the clock ends. Partners count as one. You must have at least one building that makes or needs that Good. An empty shop isn't modest, it is empty.
- **Reward:** the Side with the most loses a quarter of it, and the Side with the least gets it. The others are left in peace.
- **If nobody answers:** the count happens anyway. It isn't an invitation. Nobody pays when all hold the same, and several with the least share what they get.
- **The dilemma:** sell before the count, and the price falls because everyone sells. Or hold on, pay the tax, and buy your rivals' panic at half price. The Auditor is really an event about the minute *after*.

### The Pact of Silence

![A bell in a frame, with one rope and one small bell for each Side](art/map-events/pact_bell.webp)

A guild asks every Side to sell none of one Good for 3 minutes, after 15 seconds to stop your sell lines. If all of them manage it, the guild will be grateful in cash.

- **Announced:** the Call names the Good, the one that most Teams sold in the last minutes.
- **On the Map:** a great bell in a frame, with one rope for each Side. Sell even one, and your rope pulls. Everyone hears the bell, and everyone sees which rope moved.
- **Win by:** keeping quiet, all of you.
- **Reward:** 150 Credits to every Side. The Good's price rises by 10% every 45 seconds, because nobody is selling. The first sale ends both.
- **If nobody answers:** silence is an answer. This event pays out if nothing happens at all.
- **The dilemma:** the price climbs, and the first to break the pact sells everything at the top. The second gets much less. The bell only says that it was you. It doesn't stop you. A sale you were forced to make rings it too. In 1v1 it is short and cruel, and people remember it in the next match.

### The Runaway Pack Train

![A six-legged pack beast with crates, and a Worker holding out a bowl of grain](art/map-events/pack_beast.webp)

A caravan has lost its driver. Twelve animals with full loads wander over the Map. They aren't frightened, only disappointed.

- **Announced:** the Rumour shows where the caravan stopped. At the Call the animals begin to spread.
- **On the Map:** an animal follows the last Worker who fed it, slowly. It stops when it is hungry again, after about 40 seconds of walking.
- **Win by:** leading animals to your HQ. Each meal costs 2 food, and any food will do. An animal always prefers a better meal: Rations before Paste before Berries before Grain.
- **Reward:** the load, 8 of a Good that you only see when the crate is opened at home.
- **If nobody answers:** after 4 minutes they find their own way to the edge of the Map and are gone.
- **The dilemma:** a rival with Rations can wait near your HQ and call away an animal that you have fed for two minutes. Do you walk many animals on Grain, or two on Rations? Somebody will spend 20 Rations on 8 Planks, and be very proud.

### The Exhibition

A hall, a stage and a row of tables under white cloths. The judges want to see something that they haven't seen today.

- **Announced:** the Rumour gives everyone time to think, which is the trouble.
- **On the Map:** each Side brings one crate with 5 of a single Good. A cloth covers it, but the Worker carrying it can be seen, and where they came from.
- **Win by:** showing the *finest* Good that **nobody else brought**: the one with the highest normal price. If two Sides bring the same, both are out, partners too. Of two that cost the same the one shown first wins. It ends early once everybody has shown something.
- **Reward:** a medal. For the rest of the match, what that Side makes of this Good sells a fifth above the market price. The medal ends when the Side is bought. All shown Goods stay with the judges.
- **If nobody answers:** the judges give the medal to themselves and leave.
- **The dilemma:** Engines beat everything, unless your rival thinks so too. Is it a night for Rations? In 1v1 it is one round of a guessing game, with 5 Engines on the table.

### The Burning Warehouse

![Workers carry crates out of a burning warehouse while two others bring water](art/map-events/burning_warehouse.webp)

An old warehouse is on fire. Sixty crates and a crowd with different ideas about what to do first.

- **Announced:** no Rumour. It is a fire. The Call comes with smoke.
- **On the Map:** the fire starts at the back and eats one row of crates every 20 seconds. The rows at the back hold the finest Goods. After 4 minutes at most it is over. A Worker carries out one crate per trip, and nobody gets hurt.
- **Win by:** carrying. You keep what you bring out.
- **Reward:** the crates. And every 5 Ice or Stone thrown on the fire buys 15 more seconds, for everyone.
- **If nobody answers:** it burns down. The market loses that stock, and prices stay up for a while.
- **The dilemma:** everybody wants the fire to go slower, and nobody wants to hold the bucket. The Side with the buckets has saved half the building and gets nothing for it. So the nearest rival should leave a crate behind for them, and won't.

## Long Combined objectives

Here people may fight about it. Each card says plainly whether it is won by **force**, by **Goods** or by **rivals helping each other**. Goods must really travel there, by Worker or by Cart, and the road is where most of these are lost. Renown numbers show proportions: 1 is small, 3 is large.

As built, Long Combined has no Credits, Market or Traders yet. So a prize in Credits is a heap of Goods on the ground, where anybody can fetch it. Renown is counted and shown, and to have the most is the Breakthrough for The Assembly. It wins the match too, as [Long Combined](long-combined.md#renown) says. Workers bring what is asked for on foot, and Carts as far as a road leads. An event that nobody could answer now, such as the Road Eater without a road, waits in the deck.

### The Stalled Colossus

![A huge rusty walking machine with a cold boiler, a ladder and two people with a shovel](art/map-events/stalled_colossus.webp)

A war machine from somebody else's war sits in the middle of the Map. It isn't broken. It ran out of Coal.

- **Announced:** it is there from the start, moss and all. The Call says that its valve has opened and it can be fired once.
- **On the Map:** by **force and Goods**. Its boiler takes 40 Coal or 40 Gas from anyone standing next to it. The Side that gave the most when it is full becomes its driver.
- **Win by:** holding the ground around it while your Coal arrives, slowly, by Cart.
- **Reward:** the driver draws one route, and can't change it. For 5 minutes the Colossus walks it and stamps on every building in its way except an HQ. It doesn't care whose they are.
- **If nobody answers:** it cools down again and waits for its next card. It is patient.
- **The dilemma:** everyone sees the route the moment it is drawn, and has time to move their Units away or to attack your half-empty home. When the fire is out it falls, and leaves 120 Metal lying in your rival's yard. You have flattened a district and paid for the new one.
- **Cost to build:** Medium. One Unit much larger than a Hero. It only walks on broad lanes that the Map generator keeps open, so it doesn't need the normal pathfinding.
- **As built:** the driver names up to 3 places and then sends it off. It walks to them in straight lines, over Cliffs and everything else, so the Map keeps no lanes open for it. Whoever brought 10 fuel or more and doesn't drive gets 1 Renown. It asks for help with an offer. It needs a place of its own that is as far from everybody, beside the common ground. In a free-for-all only the middle is, and the common ground has it, so there the Colossus isn't in the deck.

### The Keep in the Weather

A ruined keep with a good roof stands where two roads cross. In sunshine nobody needs it.

- **Announced:** the Call comes in the **Omen**, not in the Calm. You have as long as the Omen lasts.
- **On the Map:** by **force**. The keep shelters 12 Units. Everyone outside it takes the Storm in full. You must have at least one Unit inside when the Storm begins *and* when it ends.
- **Win by:** being the only Side inside when the sky clears.
- **Reward:** 2 Renown, and the keep's toll until the next Storm: Traders stop there first, and buy from you before anyone else.
- **If nobody answers:** neutral bandits move in, and take one crate from every Cart that passes, until someone throws them out.
- **The dilemma:** an army of thirty has twelve dry places. Do you send twelve and hope, or come with everybody and watch eighteen of them freeze outside a door? The clever attack comes in the last minute of the Storm, by people who have suffered for it.
- **As built:** instead of Traders, travellers leave food and Parts at the keep until the next Storm. If two Teams are inside when the sky clears, nobody holds it. Its walls don't stop anybody from walking in. Bandits take 5 pieces from a Cart that passes.

### The Paymaster's Wagon

![An armoured wagon with a driver, two pack animals and a hired guard](art/map-events/paymasters_wagon.webp)

Three iron wagons cross the Map from edge to edge, with the wages of an army that is somewhere else.

- **Announced:** the Rumour gives the road. The Call gives the hour. Discretion isn't their strong side.
- **On the Map:** by **force**, either way. Three wagons roll slowly along the main roads for one Calm. Any Side may walk with them, and any Side may rob them.
- **Win by:** *escorting*: have Units near a wagon when it leaves the Map. Or *robbing*: stop it and carry the chests home by hand.
- **Reward:** each escorted wagon gives 1 Renown and 60 Credits, shared between all escorts. Each robbed wagon gives 200 Credits, and costs you 2 Renown.
- **If nobody answers:** they arrive safely and tell everyone how safe your country is. More Traders visit in the next cycle, for all Sides.
- **The dilemma:** you must pick a side before you know what the others pick. Escort with four Units, and you have promised to fight whoever turns up with twelve. And nothing says that you can't be a good escort for two wagons.
- **As built:** each wagon has 2 guards. The escort's tip and the robber's chests are Goods on the ground. If nobody answers, a small present lies before every HQ.

### The Champions' Ring

Three stones, a rope, and an old custom: once in a while the Heroes settle something among themselves.

- **Announced:** in the Rumour, so that a dead Hero has time to come back.
- **On the Map:** by **force**, for Heroes only. A round ground with a rope around it. No other Unit can enter or shoot inside. It is open for 3 minutes.
- **Win by:** being the last Hero in the ring. A Hero at the end of their health is thrown out alive, and is too hurt to use abilities for a minute. You can also ring the bell and step out.
- **Reward:** 2 Renown to the winner. Everyone who entered and didn't ring the bell gets 1.
- **If nobody answers:** the prize goes into the next Ring, which is then worth double.
- **The dilemma:** for three minutes everyone knows where your Hero is, and that they aren't at home. You can send yours to win. You can also send yours to stand there and talk, while your army is somewhere else.
- **As built:** other people may walk over the ground, but they neither harm the Heroes in it nor are harmed. It ends early when, after a minute, only one Team is left. If several are left at the end, nobody has won. Whoever walks out has rung the bell.

### The Refugee Column

Sixty people come down the road with handcarts, from a place that had one Storm too many. They ask everyone the same question.

- **Announced:** the Rumour says how many. The Call says what they need: beds, Clothes and Rations until the next Storm.
- **On the Map:** by **Goods**. They camp on neutral ground. Each Side makes a **promise** in public: how many people it will take.
- **Win by:** keeping it. Each promised person needs a free bed at home, and 1 Clothes and 2 food brought to the camp before the Omen.
- **Reward:** 1 Renown for every 10 people who arrive, and each of them brings 1 Parts as a present. Living Factions get their next arrivals much sooner too. The Unit cap still counts.
- **If nobody answers:** they walk on into the Storm. Nobody loses anything that can be counted. For two cycles no neutral people will ask anyone for anything, and no Trader comes.
- **The dilemma:** promise 40 and you have the Renown of a saint, 40 cold beds to build, and a Storm in six minutes. A broken promise costs twice what a kept one gives. Promise 10, and someone else becomes the saint.
- **As built:** a promise is for 10, 20 or 40 people. If nobody answers, no Map event comes for two Weather cycles, and the peoples keep their gifts for as long.

### The Question Machine

![A wall of brass drums and dials, and a scholar reading a strip of paper](art/map-events/question_machine.webp)

A calculating engine in a ruined hall. Feed it, and it explains something. It chooses what.

- **Announced:** the Call shows the title of the technology on its dial. It is always one that **at least one Side already has**.
- **On the Map:** by **Goods**. It eats Instruments, 3 for a full answer, and works for one Side at a time, in the order in which they put the first one in.
- **Win by:** bringing 3 Instruments along a road your rivals can also see.
- **Reward:** most of the Knowledge for that technology. A Side that already has it gets nothing but a rude noise.
- **If nobody answers:** the dial turns to another technology in the next cycle, once. Then it goes to sleep.
- **The dilemma:** the leader has nothing to learn here and a lot to lose. They may jam it: 20 Stone in the funnel makes it chew for 3 minutes. That is cheap, everyone sees it, and it costs 1 Renown. It is also the only way to spoil this one without a fight.
- **As built:** it gives 75% of the Knowledge, also for a technology of your next Tier. While nobody knows any technology that another Side could learn, its dial shows a building or a recipe instead, and opens that at once, whatever your Tier. It shows only things one Tier ahead of somebody. Each Side fills a tray of its own.

### The Truce Fair

For one Calm the Traders put up stalls inside a ring of white stones, and leave the rest of the Map as it was.

- **Announced:** in the Rumour, with a list of what the Traders want most.
- **On the Map:** by **Goods**, and by **nobody shooting**. Each Side gets one stall. You sell what you brought there, to Traders and to rivals, at prices you set yourself.
- **Win by:** selling. The Traders pay double for the first 20 of each Good, whoever brings them.
- **Reward:** Credits and whatever you trade for, including things your Faction can't make. The Side that sold the most kinds of Goods gets 1 Renown.
- **If nobody answers:** a very sad fair with four Traders buying from each other. No Traders next cycle.
- **The dilemma:** the ring protects the fair, not the road. Your best Carts must pass through somebody's land, twice, and the second time they carry the money. Rivals also read your stall like a letter: now they know that you have Steel.
- **As built:** it pays in tokens. They buy what lies on the tables, both the merchants' wares and what rivals brought. Merchants bring 5 of 12 possible wares. Left tokens become Rations. The 1 Renown needs at least 5 pieces of a kind. If nobody answers, no Map event comes for one Weather cycle, and the peoples keep their gifts for as long.

### The Cracked Dam

![Two crews on scaffolds repair two cracks in a dam, above a farm](art/map-events/cracked_dam.webp)

An old dam above the valley has two cracks and one opinion about the next Storm.

- **Announced:** the way the water would take is drawn on the ground from the first minute of the match. At the Call it gets a clock: the next Storm.
- **On the Map:** by **rivals helping**. There are two cracks, and each needs 30 Stone. One Side can only mend one of them, because the second always breaks open again while the first crew is resting.
- **Win by:** two rival Sides, one crack each, before the Storm.
- **Reward:** 1 Renown to each of the two, and the lake: a building by the dam gives them both Water for the rest of the match.
- **If nobody answers:** the water comes. On the drawn path it washes away roads, farms and everything lying on the ground, and leaves mud until the next Calm. Buildings are damaged and don't fall. After that the valley is the best farmland on the Map.
- **The dilemma:** the Side that lives up on the High ground is in no hurry at all. It might want to be paid for its Stone, in Bread, in advance. And someone with nothing on the path at all may prefer the flood, and be suddenly very short of Stone.
- **As built:** it comes only in the Forest. The way of the water is drawn from the Call on. Once mended, the lake is a Water Deposit for everybody. After a flood Herbs grow in the valley. Like the Colossus it needs a place of its own that is as far from everybody, so it isn't in the deck of a free-for-all.

### Two Keys

![A vault door with two keys. White stones mark the ground where nobody can fight](art/map-events/two_keys.webp)

A vault door, two locks, and a hint from the builders about what they thought of people.

- **Announced:** in the Rumour. White stones appear at the Call.
- **On the Map:** by **rivals helping**. The locks are 20 metres apart. Units of two *different* Teams must turn them within 5 seconds of each other.
- **Win by:** turning up, turning your key, and picking a lever: **share** or **grab**. The levers are hidden until the door opens.
- **Reward:** six crates of Skilled and Fine Goods. Both share: three each. One grabs: they get five, the other gets one. Both grab: one each, and the door shuts on the other four.
- **If nobody answers:** the vault stays closed, and comes back later with two more crates in it.
- **The dilemma:** you will meet this Side again in every other shared event of the match, and everyone reads the result. It is also possible to share nicely, and then follow three crates out of the white stones with twelve friends.
- **As built:** the crates lie at the two locks among the white stones, and whoever fetches them has to walk out with them. If nobody fetches them they stay for anybody.

### The Road Eater

![A huge worm breaks through a paved road and is about to swallow a Cart](art/map-events/road_eater.webp)

Something under the ground likes the taste of traffic.

- **Announced:** the Rumour is a line of cracks. It goes toward the **busiest road on the Map**, whoever owns that.
- **On the Map:** by **rivals helping**. Every cycle it comes up once, eats a long piece of road and any Cart on it, and sleeps. Three war drums stand on neutral grounds. All three must be beaten at the same time for one minute, by 4 Units each. One Team can man only two.
- **Win by:** three drums, at least two Teams.
- **Reward:** it leaves for good. Each drum crew gets 1 Renown, and the last hole is full of Ore for everyone.
- **If nobody answers:** it eats again next cycle, the busiest road once more. It never touches buildings. It doesn't have to.
- **The dilemma:** the owner of the busiest road is usually winning, and now needs a favour from people who are losing. They will want something for it. The clever victim sends its Carts the long way round for a while, until somebody else's road is the busiest.
- **As built:** it comes up 75 seconds after the Call and then every 10 minutes. It is full after 3 meals and leaves. It asks for help with an offer. In 1v1 it is in no deck.

## World events

Each belongs to one kind of place and can't happen anywhere else. They change the ground, not only the score, and they use the same clock. Most could work in both modes; the three that are built come only in Long Combined. In Short Economy, read *Units* as Workers and forget the swords. Weather cycles become the time between two events.

### Forest: The Walking Oak

![An enormous oak walks on its roots, with lanterns in its branches, and a person offers it water](art/map-events/walking_oak.webp)

The oldest tree in the forest gets up. It has thought about it for a long time.

- **Announced:** the Rumour is birds, all of them, leaving at once.
- **On the Map:** the Oak walks for three Calms and stands still in between. Where it rests, every Wood Deposit nearby fills up again, a third more each time.
- **Win by:** making it stop near you. It goes to the largest offer of Water and Herbs put on the ground in its sight, and away from fire and axes.
- **Reward:** a forest at your door that you had already cut down. After the third stop it takes root for good, and gives a slow trickle of Wood and Herbs to whoever lives there.
- **If nobody answers:** it stops in the middle of the Map, and starts a new wood there.
- **The dilemma:** you can also fell it. That is 200 Wood at once, today, and nobody else gets it. It is a very big tree, everyone will see it come down, and the Sylvaren player will want to talk to you.
- **Cost to build:** Medium. It is an Obstacle that moves, but only a few times per match, along a lane checked beforehand.
- **As built:** gifts are brought to the ground where it first stands. In each Calm it walks once, to the colony that brought most since its last walk, and never to one that struck it. After the third rest it becomes three Wood Deposits and one of Herbs, for anybody. It is a neutral Unit and blocks nobody.

### Forest: The Boar Year

Too many acorns last autumn. Now there are three hundred boars, and they have found the farms.

- **Announced:** the Rumour shows the herd at the edge, already looking at someone's Berries.
- **On the Map:** the herd eats one farm or Berry Deposit bare, then goes to the next nearest. It flees from people who make a line: 4 Workers side by side turn it around.
- **Win by:** driving it. Into your own fence, or away from it.
- **Reward:** 60 Meat if you close 4 Workers behind it inside your colony. Short Economy has no Meat, so there it is 60 Rations. Either way it costs you one field first, because something must bring them in.
- **If nobody answers:** they eat about a third of all farms, then leave. All those fields give more in the next cycle, for reasons that nobody discusses at dinner.
- **The dilemma:** every push sends the herd toward somebody. A line of four Workers with sticks is the cheapest weapon in Short Economy, and it is perfectly legal.
- **As built:** the herd is seven boars. A line of 4 can send it up to 35 metres, once every 12 seconds. It is caught where it ate, within 24 metres of your HQ, by a line that stands for 5 seconds. Bare fields grow nothing for 5 minutes and rest meanwhile. It comes only in Long Combined.

### Mineral planet: The Singing Seam

A seam of the purest Crystal comes to the surface. It hums. With each blow it hums a little higher.

- **Announced:** everyone hears it, and the note rises for the whole event. The number is on the card too.
- **On the Map:** 40 pieces of Crystal in the open. Each piece taken adds a crack. At a number between 25 and 40, drawn before the match, the whole seam shatters. All that is left is dust.
- **Win by:** taking what you can, and stopping in time. Each Worker takes one piece every 10 seconds.
- **Reward:** the Crystal. If all Sides step back for a full minute before it breaks, the seam settles. It then becomes a normal, rich Deposit for the rest of the match.
- **If nobody answers:** it sinks again, and hums a bit more quietly.
- **The dilemma:** at 24 it is safe, and everyone knows it. At 25 you have one Worker there and so has your rival. If you both stop, the seam is there forever. If you stop alone, you have only stopped.
- **As built:** what is cut lies beside the seam in small heaps, and whoever carries it off has it. It comes only in Long Combined.

### Frozen world: The Breathing Hole

There is something large and slow under the ice, with a light on its head. Every hundred years it needs some air.

- **Announced:** the light moves under the ice during the Rumour. Five thin places are marked.
- **On the Map:** any Side can keep a hole open by burning Coal or Wood there. It comes up at the **warmest** hole when the clock ends. You see the steam of each hole, but not the exact number.
- **Win by:** burning the most fuel at one hole. Fuel at the others is just a nice fire.
- **Reward:** it breathes out what it has swallowed over the years: 10 Parts, 6 Engines and a good hat. The people at that hole get it.
- **If nobody answers:** it breaks through where it likes. The ice there is open water until the next cycle, and one road may be in it.
- **The dilemma:** fuel burnt here is missing in your stoves when the cold Storm comes. If you are losing the bidding, you can still heat a *second* hole and make the leader nervous. A wall of steam can be an army of stokers, or three wet logs.

### Desert: The Dune Moves On

The great dune takes a step to the left. Under it there is a street, with shops.

- **Announced:** the Rumour shows which way the dune will move. The Call says when it will come back, to the second.
- **On the Map:** a buried town of twelve houses. Workers search a house for 30 seconds each. The best houses are at the far end.
- **Win by:** searching and leaving. The sand returns from the far end, one row of houses at a time.
- **Reward:** old Goods: Glass, Tools, Instruments. And in one house there is Knowledge in Long Combined, or a Claim in Short Economy.
- **If nobody answers:** the sand closes. The town will be there again in some later match, and so will the shopkeepers.
- **The dilemma:** a Unit that is caught isn't dead. It sits in a cellar with good provisions, and comes out when the dune moves again, two cycles later, rested. But you don't have it until then, and it still counts for your Unit cap. How much is one more house worth?

### Desert: The Last Well

All the wells fall dry but one. It has a bucket, a rope and, from today, an owner.

- **Announced:** a whole cycle early. Water in the wells falls a little each minute, and everyone can see it.
- **On the Map:** one well on neutral ground, with white stones around it in Long Combined. For one cycle all Water comes from here.
- **Win by:** becoming the keeper: the Side that brought the most Stone to repair the well before the drought began.
- **Reward:** the keeper sets the price of Water, in any Good. They must sell to all who pay, and everyone sees the price.
- **If nobody answers:** the well is free, slow, and has a very long queue.
- **The dilemma:** if the price is high, you grow rich. But if more than half of the other Sides go without Water for two minutes, the white stones turn grey and the well has no keeper. In Short Economy the rope is cut and it is free for all. The right price is the highest one that people will still hate you for quietly.

### Swamp: The Bog Accepts One

The bog has swallowed many things and forgotten none. Today it would like to trade.

- **Announced:** the Rumour is bubbles. The Call is a bell under the water, ringing from a church that nobody built.
- **On the Map:** a round black pool. Each Side may put in **one thing**: a crate of Goods, a Cart or, in Long Combined, one of its own buildings, which quietly goes under where it stands.
- **Win by:** giving the most valuable thing. Nobody sees what the others gave.
- **Reward:** the bog gives back something that it took a century ago, one step better than the best gift. A crate of Planks may win you Tools. A building may win you a relic building that no one can make anymore. The other gifts are kept, and one of them is what somebody will get next time.
- **If nobody answers:** it takes a bit of road from everyone, and burps.
- **The dilemma:** a cheap gift is lost for almost nothing and wins almost never. A great gift is lost completely if someone gave a greater one. And if all give nothing much, a single Smelter wins the day. Have you got a Smelter you never liked?

### Volcanic world: The Polite Volcano

![Lava runs down three channels. Two gates are shut, the third is still open, toward somebody's houses](art/map-events/lava_gates.webp)

It always gives a warning, always takes one of three channels, and never says which.

- **Announced:** the three channels are on the Map from the start, each running past somebody's land. The Call gives three minutes, or one Calm in Long Combined.
- **On the Map:** at the head of each channel stands an old gate. A gate shuts with 20 Stone, and can be opened again by hand by anybody who stands there for 20 seconds. The lava takes the channel that is open. If several are, it takes the lowest.
- **Win by:** deciding where it goes. At least one gate must stay open, or the mountain opens all three.
- **Reward:** when it has cooled, that channel is lined with rich Ore, Sulphur and black Glass. The land beside it is the best on the Map.
- **If nobody answers:** all three channels get a third. Everybody loses something and gets a little.
- **The dilemma:** you want the lava *beside* your town, not in it. Leave your gate open, move two buildings, and earn from it for an hour. Or shut yours and send it to your rival, who may have wanted exactly that, and is now shouting very convincingly.

### Sea and islands: The Long Low Tide

One morning the sea is gone. It has left its things on the floor.

- **Announced:** a cycle early in Long Combined, by a line of old marks on the harbour wall. In Short Economy with the Rumour.
- **On the Map:** for one Calm the sea floor between the islands is dry ground. There are wrecks on it, and it is the shortest way to everywhere.
- **Win by:** using it before it ends. The water comes back in four broad bands, each with its own clock, the deepest first.
- **Reward:** the wrecks hold Metal, Glass and Salt. In Long Combined the real prize is the way itself: Carts and armies can cross where nobody has built a wall.
- **If nobody answers:** the sea returns, and has tidied up.
- **The dilemma:** each Worker in a wreck is one who isn't carrying your exports along the short road. Units who are caught are washed to the nearest shore alive, without cargo and without their weapons' Ammo or Mana. The nearest shore may be your rival's kitchen garden.
- **Cost to build:** Medium. The walkable sea floor is made with the Map, and opened and closed in four pieces.

### Under the ground: The Cave Is Listening

![A huge ear of fungus in a cave wall, and people who try to be quiet](art/map-events/listening_ear.webp)

In the wall of the largest cave there is an ear. It is asleep, and everyone would like that to continue.

- **Announced:** the Rumour is dust falling from the roof. At the Call each Side gets a noise number that all can see.
- **On the Map:** every working building makes noise, and so do Carts and fights. Smelters are the worst, farms are silent. You may switch buildings off, one by one, and on again.
- **Win by:** at the end of each of three minutes, *not* being the loudest. Stones fall on the loudest colony then, and damage three of its buildings.
- **Reward:** the quietest Side that kept at least three buildings working finds a gift at its door in the morning: 20 Mana, wrapped in moss. Nobody has seen who brings it.
- **If nobody answers:** the whole Map gets stones, once, and then the ear turns over.
- **The dilemma:** the biggest colony is always the loudest, so it must go nearly dark. The second loudest must only be quieter than *that*, and could stay open and earn. But if the leader switches everything off at the 58th second, somebody else is suddenly the loudest one in the room.

### Sky islands: The Passing Island

A piece of land drifts by, with trees on it and a goat. It is nobody's yet.

- **Announced:** long before. You can see it coming, and it is in no hurry.
- **On the Map:** it floats past the edge of each Side's land for two minutes, in turn. While it is near, you can throw chains: 5 Metal each, and 2 Workers to pull.
- **Win by:** having more chains on it than anyone else when it has passed all Sides. Chains thrown earlier hold, and pull against yours.
- **Reward:** it docks at your edge and stays: new ground to build on, a Deposit of Crystal, and the goat.
- **If nobody answers:** it drifts on. It has a long way to go.
- **The dilemma:** the first Side throws its chains blind, and the last knows exactly how many it needs. But the last can also run out of Metal. If two Sides end up equal it breaks in the middle, and each gets a half. Two rivals with sense would agree on this at once, and then one of them throws a sixth chain.
- **Cost to build:** Medium. The Map keeps an empty place at each Side's edge where it can dock.

### Ruined city: The Old Law

![A tall mechanical constable with a loudspeaker for a head writes someone a fine](art/map-events/constable.webp)

The power is back on for a day, and with it the constables. They still enforce the law. They have only lost the people.

- **Announced:** loudspeakers read out three laws at the Call, one for each part of the event.
- **On the Map:** each law holds for two minutes, for everybody. For example: *no Carts on paved roads*, *no more than six persons in one place*, *no smoke*, *shops must be open*. Constables walk the streets and write fines.
- **Win by:** obeying, or by paying for not obeying. A fined Unit stands in the corner of the police station until you fetch it with 5 of any Skilled Good.
- **Reward:** the Side with the fewest fines gets the key of the city: one ruined factory that works by itself, without crew and power, until the next event.
- **If nobody answers:** the constables fine each other. The key goes to nobody.
- **The dilemma:** each law hurts one way of living much more than another. All three are known from the start, so you can plan. Perhaps you break the second law on purpose, take twelve fines, and finish your Engines. In Long Combined, *no weapons in the street* makes the next two minutes very interesting for someone with patience.

## Neutral peoples

Small settlements and visitors who were here before you, and expect to be here afterwards. They are the way to **Renown** in Long Combined. In Short Economy they are only the customers behind other events, and have no opinions about you.

How it works: a Map has three of them, all shown from the start. Each keeps a **liking** for every Side, from 0 to 5, and it is public. Do what they want and it rises by one per cycle at most, so it can't be bought in a rush. The Side they like best, from 3 upward, may fly their flag. It holds the gift and 3 Renown for as long as the flag is up. A grudge takes the liking to 0 and keeps it there for three cycles.

Several of them dislike each other's friends. Nobody can fly all the flags, and that is intended. Robbing or attacking a people is possible. It gives you a few crates, once, and an account with all of them.

### The Long Wicks

![A tall hooded figure on stilts lights a lamp at the side of a road](art/map-events/lamplighter.webp)

Nobody has seen one without the hood, and nobody has seen one at the same height twice. They only want the dark to be somewhat shorter.

- **Want:** a lamp post at every crossing of your roads, and 3 Coal per cycle at their hut. They will walk any road that is lit, whoever owns it.
- **Give:** in a Storm, Carts and people keep working on lit roads. And you see everything that moves in the light.
- **Grudge:** a lamp that goes dark because you didn't bring the Coal. They come and stand under it, all of them, and don't say anything.
- **The dilemma:** so does everyone else who has their liking. A lit road shows your Carts to half of the Map. And the [Moth Abbey](map-events.md#the-moth-abbey) is just over the hill, and hates every lamp of them.
- **As built:** the lamp is a building of its own, the Crossing Lamp, which one can build only where they live. It burns in a cycle in which you brought the Coal and in the next one. Everyone they like at least a little sees what moves in the light of any lamp. Only the Side with the flag works on in a Storm, and only at its own lamps.

### The Moth Abbey

![A moth in a monk's robe with a snuffed candle and a piece of cloth with holes](art/map-events/moth_monk.webp)

Moths who have given up light, with great difficulty. They copy books, eat curtains and know what is going to happen.

- **Want:** 5 Cloth per cycle, for the library, they say. And darkness: no lamp, no furnace and no Generator within sight of the abbey.
- **Give:** the next card. The Side with their flag is told, alone, which event comes two cycles from now, and what the Storm after this one will be.
- **Grudge:** light. One lamp is enough. They fly into it, and then they are embarrassed, and then they are angry.
- **The dilemma:** their hill is on good land, with Coal in it, and a furnace there would pay for itself quickly. What is it worth to know the future, if you mustn't build next to it? A rival may also put up one cheap lamp beside your border. The abbey does check whose it is, but not before the next Calm.
- **As built:** they tell the Map event after the next one and the strength and wind of the next two Storms. They look when a cycle ends, so a lamp taken away before that is forgiven. Every lamp, every watch fire, every charcoal clamp and every building with a chimney is light.

### The Dry Ferry

![A house-boat on wheels in the middle of a desert, with a ferryman, an anchor and washing on a line](art/map-events/dry_ferry.webp)

Forty people who live in boats on dry land. The river went away in their grandmothers' time. It will be back, they say. They have kept the timetable.

- **Want:** 5 Planks per cycle for repairs, and that nobody builds on the old river bed. It is a broad strip right across the Map, flat, open, and perfect for a road.
- **Give:** their boats have wheels. They haul your Goods across the bed, for free, as fast as a Cart on a paved road.
- **Grudge:** any building or road on the river bed, by you. They will knock, and explain about the river again.
- **The dilemma:** it looks like a joke, and the best road on the Map costs you only the liking of forty mad people. But they are right. Once per match, in a Storm between the fifth cycle and the tenth, **the river comes back**, and takes everything in the bed with it. Whoever flies their flag is told one cycle before.
- **As built:** three boats serve the lines of the Side with the flag, 10 Goods a trip, from one bank to the other. The river leaves HQs alone, and whoever stands in it is carried to the bank. Everyone reads which Storm it was, afterwards.

### The Slow Court

![Three huge stone judges on their seats, two of them awake, and a small person who reads out a complaint](art/map-events/slow_court.webp)

Three judges of stone, who speak about one word per minute. They are always right, and always late.

- **Want:** a case. A Side brings 10 Stone and complains about something that a rival *really did*: a robbed wagon, a broken promise, a jammed machine, an attack on a neutral people.
- **Give:** justice, two cycles later. The guilty Side pays you back double what the act cost you, from its next deliveries, and loses 1 Renown. With their flag you wait for one cycle only.
- **Grudge:** a complaint without a case. They have woken up for this. You pay instead.
- **The dilemma:** the game remembers everything, so the truth is never in doubt, only the cost. The accused sees the complaint at once, and has two cycles to settle with you in private, for less. A case is often worth more as a threat than as a verdict. And after all, what have *you* done lately?
- **As built:** a Side can complain once in a cycle, and only of what happened in the last 3. What cost no Goods counts as 10 Stone. The guilty pays out of its stores as soon as it has something. The accused can pay the single price until the verdict, and whoever complained can take it back.

### The Retired Regiment

![An old soldier in an armchair with a wooden leg, tea, and beans growing up three swords](art/map-events/retired_regiment.webp)

Two hundred soldiers who agreed one morning, on both sides, to stop. They grow beans now. The beans climb up swords.

- **Want:** quiet. No fight within sight of their valley, for a whole cycle at a time. And 5 of any comfort per cycle: Bread, Clothes or Medicine.
- **Give:** once per flag, they will stand up. Point at any place on the Map. Two minutes later they march there in good order, sit down between the armies, and it is ringed with white stones for two minutes.
- **Grudge:** a battle in the valley. It counts against the Side that attacked first, and they know very well who that was.
- **The dilemma:** you have it only once, and everyone knows that you have it. Do you use it to save a wall that is about to fall, or keep it so that nobody dares to try? A rival who wants to get rid of it can bring the war to the valley, and let you shoot first.
- **As built:** if there was a fight, the Side that attacked first has a grudge to live with, and nobody else has met the wish in that cycle.

### The Unpacked Circus

![A circus wagon folded out into a stage, with a small crowd in front of it](art/map-events/unpacked_circus.webp)

They came for one night, some years ago. They will leave as soon as everything is packed.

- **Want:** a full house. They move into the town that invites them, on a free spot of 4 x 4 cells. There a quarter of your Workers must stand and watch for one minute of every cycle.
- **Give:** joy. As long as they are in town, one comfort of your people is met, without any Goods. For Factions without comforts, everyone works a little faster on the day after the show.
- **Grudge:** an empty bench. If the crowd is too small they leave in the night, and take one Cart. It is theirs now. It has stars on it.
- **The dilemma:** a circus is open to the public. While it plays, every Side that also likes it sees your whole town, as a guest. The clever ones will attack during the show, and the very clever ones have bought tickets.
- **As built:** any Side without a grudge can invite them while they are in nobody's town. They stay for 3 cycles, leave as friends, and let others ask first for a cycle. Their comfort begins after a full house. A Side that has no Cart loses none.

**As built** for all of them: there are six, and a match has up to three. A liking of 3 raises the flag, of 5 is the most, and a flag is worth 3 Renown while it flies. They judge when a Weather cycle ends. Only what one does in a [Glade that has them as neighbours](glades.md#twists) moves their liking at once, by 1. A grudge lasts 3 cycles. An attack on one costs 2 Renown and brings a grudge of all of them. A settlement can't be destroyed, only robbed, and only once. An [envoy](research.md#envoys) speaks for its Side there. The Host can leave them out in Match setup ([ADR 0046](../../adr/0046-a-people-is-wishes-and-gifts-and-a-story-outlives-its-owner.md)).

## Chains of events

A chain is one story in three steps, with two or three events between the steps. The first answer decides what the second one *is*. In Long Combined there is one chain in each match. In Short Economy they are off, except for the Company, which was made for it.

Each step uses a normal place in the deck, so a chain doesn't add more noise. A small mark on the card says that there is history here, and the card repeats what was done, and by whom.

### The Egg

![A huge scaled egg in a crater, with a glowing crack and ropes around it](art/map-events/the_egg.webp)

Something falls from the sky in the night. In the morning it is warm, taller than a house, and obviously not finished.

- **First:** the Egg lies in its crater. You can **haul** it home with 8 Units and ropes, slowly, along a road that everybody watches. You can **sell** it to the Traders, who give 300 Credits and don't ask. Or you leave it alone, and all others do the same.
- **The dilemma:** the best path is also the longest and the hungriest one. You must keep a large, clumsy child for an hour without knowing how big the mother is. The answer is: very.

| What was done | Then | Last |
| --- | --- | --- |
| Hauled home | It hatches in your town. It eats 10 Meat per cycle, follows your Carts and sits down on roads. Rivals may lure it away with more Meat. | The mother comes in the Omen. If the child is well fed, she lies down around your town, and the Storm doesn't reach it. She leaves her scales, which are as good as 40 Steel, and you gain 3 Renown. If it is hungry, she takes it, and one district. |
| Sold | The Traders' camp has moved to the edge, and is very quiet. They offer the Egg back at half the price, then at a quarter. | The mother follows the smell from owner to owner, in order. Each loses one building. Whoever has it at the end can still give it back, with an apology in Meat. |
| Left alone | It hatches in the crater. For one cycle, no one wants to be the first to go near it. | She lands, looks at everyone for a long time, and takes it home. Each Side finds 10 Steel worth of scales in the crater, and gains 1 Renown. |

- **As built:** there are no Credits in Long Combined, so the Traders leave 20 Planks for it, and want 10 back and later 5. Two crews of the same size pull it nowhere. The child sits down in front of a Cart, for a moment, and goes home again. The first Side that goes near it in the crater loses 1 Renown and gets no scales. If whoever has the Egg or the child is out of the match, it goes back to the crater, and the story ends as if it had been left alone.

### The Heir, Probably

![A person in a coat that is too big, with a paper crown, a suitcase and a hen](art/map-events/the_heir_probably.webp)

A person with a paper crown, a suitcase and a hen says that they are the last heir of the old empire, and that this is technically their Map.

- **First:** the Heir asks every Side for **support**: 5 Clothes and 5 Steel, in public. You may also call them a **fraud**, which is free. Whether they are real was decided before the match, half and half. There are three clues on the Map: the suitcase, the hen, and an old nurse in a neutral settlement. A Worker needs a minute with each, and learns it for your Side alone.
- **The dilemma:** you can know the truth, if you spend the Workers. But two Sides who *know* that it is a fraud can still crown them, and both get titles. Being right and being with the majority are different things here, and only one of them pays early.

| What was done | Then | Last |
| --- | --- | --- |
| At least half gave support | A coronation. Supporters get a title and 1 Renown. The new ruler taxes all roads: one crate in twenty, from everyone, paid out to supporters. | The empire's envoys arrive. If the Heir is real, supporters get 2 Renown more, and all the taxes stay. If not, supporters pay back double what they got, and those who called it a fraud share that. |
| Fewer than half gave support | The Heir moves in with their largest supporter, as a guest. They eat for ten, and give very good advice: their host sees the next card early. | If real, the envoys pay the host for everything, with 3 Renown on top. If not, the guest is gone in the morning, with 100 Credits. They leave the hen. |
| Nobody gave support | They open a small shop on neutral ground, selling titles for 20 Credits. It does rather well. | If real, the envoys are insulted by everyone, and no Trader comes for a cycle. If not, the Heir retires, and leaves each Side a crown. It is paper. |

- **As built:** one of the three clues is wrong, so two that agree are right. What a clue says is shown to your Side alone, and not to Spectators either. The suitcase and the hen lie on the way across the Map that is as long for every Side, and the nurse sits by a settlement. A Side that brings only a part of the support gets it back. To call them a fraud is final.
- **As built:** the tax counts the crates that Carts put down. Deals and Map events are free of it. It goes to the supporters in turn, and is paid back in the same Goods, as far as there are any. The guest eats 10 meals a cycle, of what their host has most of, and a hungry guest gives no advice.
- **As built:** there are no Credits in Long Combined. A title costs 2 Planks, a Side can buy up to three, and each lifts the mood one step for a cycle. The guest takes savings of 7 Planks along. "No Trader comes" means that for one cycle there is no Map event and no people gives anything. If the last supporter is out of the match, the Heir opens the shop.

### The Company from Elsewhere

A polite firm would like to buy a very small piece of your land. It has brought a table, a pen and a photograph of a happy town.

- **First:** the Company offers each Side 150 Credits for a plot of 6 x 6 cells next to its HQ. Everybody gets the same letter and sees who has signed.
- **The dilemma:** 150 Credits early are worth more than 300 late, and it is only a small plot. But the Company becomes what you sell it, all of you together. Each Side hopes that the *others* will say no, and signs.

| What was done | Then | Last |
| --- | --- | --- |
| All signed | A company town. Its workshop next to your HQ makes Tools and Clothes from the market, cheaper than you can. A few of your Workers go to work there, for better pay. | The Company goes bankrupt. Its workshops stay where they are, and each goes to the highest bidder. That one may be your rival, next to your HQ. |
| Some signed | A small shop on each sold plot. The owner of the land gets a rent, and gives away what goes in and out of its Stockpile, as the shop window looks right onto it. | The Company offers to sell the plots back, at double. If you refuse, it sells them to whoever pays. |
| Nobody signed | It comes back with a better offer, 250 Credits, for **one** plot only. The first to sign gets it. | It leaves its table, its pen and one crate of 10 Tools for every Side that never signed. Nobody knows if this is kindness, or if they couldn't carry it. |

- **As built:** it comes to both modes. In Short Economy half the matches have it, and never one where not all three steps fit before the bell. There every price is in Credits. In Long Combined a plot costs 10 Planks, and the one better offer is 17.
- **As built:** you can sign from anywhere, and it is final. The plot is the nearest free and level ground beside your HQ. It is shown before you sign, and nobody builds on it afterwards. "All" means all who had room for a plot.
- **As built:** a workshop hires 2 Workers of each Side, but leaves at least two at home. They are away until the Company is bankrupt. A building of the Company that is destroyed stands again at once. It buys and sells at the Market in Short Economy, and uses the stores of the landowner in Long Combined. The auction is open and ends with a last call. What nobody bids for is taken down. In Short Economy a Claim comes with the workshop.
- **As built:** if you buy your plot back, the shop goes. If not, the first other Side that pays the plain price gets the rent, and the only view of your Stockpile. If nobody pays, the shop goes too. The crates stand by the table, and a Worker has to fetch each. If the only Side that signed is out of the match, the Company makes its better offer.

## What to build first

These need the least new code, and between them they prove every part of the system.

| Order | Event | What it proves |
| ---: | --- | --- |
| 1 | The Long Barge | Announcement, clock, delivery, a price that rises |
| 2 | The Auditor | An event without a place, only a number and nerves |
| 3 | The Surveyor's Stakes | Racing with Workers on fair ground |
| 4 | The Paymaster's Wagon | The first Long objective: neutral Units on a road |
| 5 | Two Keys | White stones, hidden choices, rivals who help |
| 6 | The Dry Ferry | Liking, a flag, a grudge and one very good ending |

The Barge, the Wagon and the Champions' Ring would also work in Short Combat, which will want map objectives after v1.

## Open questions

- **Should Renown go down as well as up?** I suggest yes. Robbery, broken promises and lost flags cost Renown, so the leader can be caught. The Long Combined page decides how much is needed to win.
- **Can Sides talk and trade during shared events?** They need a way to offer something: "30 Stone for 20 Bread". I suggest a small offer card between two Sides with *yes* and *no*, that Bots can also answer. Without it, the Dam and the Road Eater only work for people in the same room.
- **Is one event per Weather cycle too much in Long Combined?** I suggest starting with it, and letting every fourth cycle be empty if test matches feel busy. A free Calm is also a gift.
- **How secret should the deck be?** I suggest showing the 20 cards but not their order. Showing nothing is more exciting once, and unfair to new players ever after.
- **Does "the winner hears it last" feel like a punishment?** It must be tried. If players dislike it, I would drop it and keep the other four rules, which work in silence.
- **Do shared events work in 1v1, where helping your rival is never good in total?** Two Keys and the Dam do, as both sides avoid the same loss or share the same prize. The Road Eater doesn't, since one Team can't be made to rescue the other. So it is left out of the 1v1 deck.
