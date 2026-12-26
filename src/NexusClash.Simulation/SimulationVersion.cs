using System.Collections.Immutable;

namespace NexusClash.Simulation;

/// <summary>
/// The version of the simulation's rules. Two builds with the same value play the same match from
/// the same inputs, so Replays and LAN Guests are only compatible within one value (together with
/// the Map generator version). Bump it whenever a change can alter how a match plays out.
/// </summary>
public static class SimulationVersion
{
    /// <summary>The simulation version this build plays.</summary>
    public const int Current = 117;

    /// <summary>
    /// Every bump since the ledger began, oldest first, as "number: what changed". Each bump adds
    /// one line at the end, so two branches that bump to the same number conflict here when merged,
    /// instead of merging silently. Tests check the numbers run consecutively up to
    /// <see cref="Current"/>.
    /// </summary>
    public static ImmutableArray<string> Bumps { get; } =
    [
        "23: the Godot-free simulation library (spec #1, PR #27)",
        "24: group moves pair slots with Robots by position, and Robots round corners from where they stand (PR #34)",
        "25: buildings snap to the 1 m Build grid with quarter turns and may stand flush; PlaceBuilding orders name grid cells (#38)",
        "26: Deposits cover 2 x 2 Build grid cells, and added Deposits snap onto the grid (#45)",
        "27: Robot avoidance is ORCA with footprint and terrain walls, and Robots aim a radius out from path corners (#32)",
        "28: Robots are half a Build grid cell wide with full clearance, look less far ahead for walls, and no longer stop at corners or walk at buildings (#47)",
        "29: Idle Robots step aside when a held-up teammate needs the space, and standing Robots make no way for enemies (#53)",
        "30: a Side may place a building over its Team's Idle Robots, which step off; Workers wait while a Robot stands on the footprint (#54)",
        "31: Goods are held, walked and sent by definition id, and weapons name the Good they fire (#65)",
        "32: each Side plays a Faction that decides its opening, roster and Robot cap; views and Replays name it (#70)",
        "33: Deposits, Worker cargo and Clusters name their Raw resource by Good id in the state walk and on the wire (#66)",
        "34: Robots hold a part for each ability (gathering, building, weapon) instead of being Workers or Combat robots (#69)",
        "35: the Match settings a Host sends and a Replay stores name the Faction of each Seat (#71)",
        "36: buildings may provide Housing, which sets their Side's Unit cap, and count down to the Units they bring (#76)",
        "37: weapons can charge enemies past their range, and shields can block shots, which shot events name (#78)",
        "38: Units Retrain inside buildings, which let them out when badly damaged or removed (#77)",
        "39: Units look for enemies to charge a few at a time, each in its own tick, and keep their post when baited; Units killed inside a building leave at the removal point; a queued Assign to Station or Deliver Cargo needs a Station (#61)",
        "40: the Elarans, a second shipped Faction, bring Mana, which every Stockpile now counts (#74)",
        "41: Units crew buildings, which work at the speed of who is inside; the Elarans open with a fifth Worker (#79)",
        "42: Heroes, one per Side, from Hero buildings of their own, with five abilities each and a respawn timer; the Bot plays them (#80)",
        "43: a match holds only the Goods and other content its Sides' Factions can reach, so Stockpiles count fewer Goods (#90)",
        "44: Units hold a list of conditions and a forced movement, which Overclock, Shield Wall and Magnet Pulse use (#93)",
        "45: casts may name a Unit, an enemy building or a Deposit, and carry a choice (#92)",
        "46: wrecks may leave Piles that Workers carry off, buildings can be Cranked until they explode, and the Unit cap counts half places (#94)",
        "47: shots may burst where they land and scatter off their mark, which shot events tell (#95)",
        "48: Heroes may take Piles as armour and draw them in, fire rockets, go on foot without their body, and Crank buildings for free (#96)",
        "49: Heroes may stick bombs to Units, roll barrels, take enemy Construction sites apart, and blow up and enrich their Side's wrecks (#97)",
        "50: a Bot may add buildings that bring Units while it has goods to spare, and the Snaggletooths have new numbers (#99)",
        "51: Sides may swear Oaths, Units may strengthen those near them and follow them on an Attack-move, and weapons may strike faster by wounds (#100)",
        "52: a Bot swears Oaths, breaks an enemy's and sends its Units without a weapon along, and Retraining may give goods back (#101)",
        "53: each Team sees from its HQ and opening Units before the first tick, not only after it (#89)",
        "54: Heroes may challenge an enemy, keep Units from dying, earn Goods by defeating enemies, and change their Side's Oath and shorten its penalty (#102)",
        "55: Heroes may drum to speed up attacks, make Workers work faster, call their Side's Combat units, and cast stronger in a rhythm (#103)",
        "56: the Gorrakai have new numbers (#105)",
        "57: a Side's unspent Goods may be a Hoard that strengthens its Units, which every viewer sees the level of (#106)",
        "58: Units may steal Goods from enemy buildings, and weapons may empty the Magazines they hit (#112)",
        "59: buildings may help those they touch, Stations may gather around any Deposit, arrivals can be paid for, and a weapon may kill its user (#118)",
        "60: the Cinderhoard, whose Bot keeps a Hoard for its next attack (#107)",
        "61: Heroes may hit harder each time, lay hidden traps, spend Goods on armour, tax buildings and make Retraining cheaper (#109)",
        "62: the Combhold; Units may fight better near their buildings, and a Station may limit the loads brought to it (#119)",
        "63: Heroes may grow with a Hoard, set ground on fire, fly where nothing hurts them, smell where enemies bring Goods, and fetch Goods from any Deposit in sight; Spearlings are weaker (#108)",
        "64: Bots steal, pull thieves back and hunt those of an enemy, and the Blackquill can be played (#113)",
        "65: Queen Amberlyn IV and The Queen Cell; a building always takes a least share of damage whatever its neighbours save it, and Stingers and Drone Guards are weaker (#120)",
        "66: Heroes may ignore a hit, fly at an enemy, make enemies attack them and show their Units the way (#121)",
        "67: Heroes may turn a hit away, swing to edges, steal with each hit, and break buildings until they are repaired; the Blackquill have Captain Jackdaw Finch, and Hookblades are weaker (#114)",
        "68: a Unit exactly level with a building's corner no longer loses its position for the rest of the match (#123)",
        "69: Madam Corvina and The Back Room; Heroes may mark whom they hit, throw blades in a fan, send a storm elsewhere, know other Sides' Stockpiles, and spoil the next batch a building finishes (#115)",
        "70: Bots may add a factory while they save, and a hoarding one keeps its Workers until its Hero building stands; the Cinderhoard's fighters and Heroes are weaker and their Workers arrive slower (#111)",
        "71: Workers arrive more slowly at the Combhold's HQ and Hex Hives (#123)",
        "72: nothing can hit Dame Vexarra while she flies, and a Bot's Skitch collects taxes once enough buildings pay them (#89)",
        "73: Bots keep hunting a thief whose first hunters died; Workers arrive more slowly at the Blackquill's HQ, Hookblades strike harder but less often, and their Bot builds its Boarding School last (#117)",
        "74: a match is played in a Match mode, which Match settings over LAN and Replays carry (#137)",
        "75: a factory may have several recipes with several outputs, and an order switches between them, which takes time everyone sees (#139)",
        "76: a match is played in an Environment, which Match settings over LAN and Replays carry (#138)",
        "77: a match may hold neutral Units and buildings, and has a second RNG for them, seeded from an Event seed the Replay carries (#145)",
        "78: buildings may stand on a Deposit that one of their recipes is for, and an Environment sets how fast its Raw resources are gathered (#142)",
        "79: Deposits may grow back or give without end where the Match mode lets them, and harvests tire a field (#144)",
        "80: an Environment may have Raw resources of its own for each Match mode, and a mode shared buildings that every Side may place (#238)",
        "81: the debug order that adds Goods may name one Good (#146)",
        "82: a match has only recipes whose inputs can be had there, a new factory starts with one supplied at full speed, and a Hero hauls from a Deposit at the speed of the Environment (#127)",
        "83: a Match mode may have a Market, Credits and Upkeep, and may turn combat off (#147)",
        "84: Sides may set lines that trade a Good by themselves, and the Market remembers its prices and large trades (#148)",
        "85: a Match mode may ask Claims for ground, Freight for deliveries and a way kept open between the HQs, and buildings can be sold (#149)",
        "86: Sides may have a Worth that everyone sees and may go into Debt, which costs interest and has a limit (#151)",
        "87: Sides may be split into Shares, which anyone buys and sells and which pay rivals a dividend (#152)",
        "88: in a Match mode that says so neighbours save input or smoke, Sides trade over the fence, and a building can be made Bigger once (#150)",
        "89: a Match mode may have a contract board, Traders that land for a while and a Broker's Office that lends Goods (#154)",
        "90: a Match mode offers no shared factory to a Faction with its own for the same Good, Upkeep may take a second Good, and deals keep to their worth (#128)",
        "91: a Seat may give Orders for several Sides, and a Side may be bought out, live on as a Branch of its buyer, and win when it is the last or at the Closing Bell (#153)",
        "92: in a Match mode that says so Heroes cost Credits and their support abilities have a second meaning, and partners send each other Goods and Credits and share the Side that is left (#155)",
        "93: Bots play Short Economy, each as a character that Match settings over LAN and Replays carry (#156)",
        "94: the Host sets the length and the opening Credits of Short Economy, and may play it without Claims or Traders, which Match settings over LAN and Replays carry (#157)",
        "95: no rival pays more for a building than it counts for in a Worth, Upkeep takes no Side past its Debt limit, and each Final Call that is stopped makes the next one on that Side shorter, and Upkeep and Bots start with another Seat each time (#157)",
        "96: a loan moves no price, a Final Call counts as stopped only when another Team took the Share, and calls on one Side can't go on for ever, what a Branch delivers is sold from its own Stockpile, its Shares can't be sold, and the last way to an HQ stays open without Claims too (#128)",
        "97: the Exchange keeps four times as much Wood, and a Hothouse grows twice as much of it in Short Economy (#157)",
        "98: a match without combat has the arrivals, crews, loads and Heroes of the Factions as they were changed in 50 to 82, and a Worker of a bigger Station shows the load it brings there (#128)",
        "99: a Match mode may have a Back Market, whose Schemes stop or guard a building and leave a Tell that exposes who played them (#158)",
        "100: a card may move the price of a Good or of Shares, spread false news, open a Side's books or hide who trades, what a Scheme cost shows in no Worth before it was played, and a trade may name what it may cost (#159)",
        "101: a Match mode may have an Auction House that sells Patents and Claims, and a Patent changes rules for its owner and whoever has a licence for it (#161)",
        "102: shocks of the world hit the Market with a forecast before each, a Side can pay to read how strong one will be, and a covered building works through it (#163)",
        "103: a Scheme may hold up a stake or a site, take a toll on Freight, take a held Scheme away, close the trade in Shares, insure a Side's buildings and change how fast its buildings work (#160)",
        "104: a Patent may welcome rival neighbours, make held Shares dearer, sell late at the top price, brand a Good, let a Raw resource stand in for others, run factories without a crew, tell of Traders, contracts and shocks early, or fold up buildings to move them (#162)",
        "105: Bots play and answer Schemes, look for Tells, doubt prices, prepare for shocks, and bid on Patents and use them, each with random delays of its own (#164)",
        "106: the Host may play Short Economy without Schemes, Patents or shocks, which Match settings over LAN and Replays carry (#165)",
        "107: what was bought or is sold while a card moves its price brings no more than it cost, and Bots no longer buy for that; a licence that is ended works for the time it was paid for; tolls and an empty Inspector show in Worth from the next settlement on; a Share bought during a rumour sells for that part of its price; a Watchman catches a Forged Claim on a site it touches, and a site keeps the Tell of its stake; a load pays one Toll Gate at most; the buyer of a building finds the Tell on it, and a Paid-up Policy covers no Strike announced before it (#129)",
        "108: Goods bought at a price a card moved stay marked in a building when it is sold, looking into news names what it is about, and a Keyframe brings back an auction as it was (#129)",
        "109: a Match mode may keep Goods in trays, Depots and at Construction sites, which Workers carry between them, and give more opening Goods (#167)",
        "110: idle Workers haul by themselves for an HQ or Depot, as many as their Side says, and one building of a Side may have First call (#168)",
        "111: a Match mode may have Dirt and Paved roads and Rail-bed, which change how fast Units go, and a Faction may carry on roads only (#170)",
        "112: what a viewer sees of a building without a Stockpile says why it stands still (#169)",
        "113: a Match mode may have power, which Generators make out of fuel, Pylons carry and Accumulators store (#174)",
        "114: a Match mode may have Carts that Workers pull on roads along lines between HQs and Depots, Cart Yards that make them, and signs at crossings (#171)",
        "115: a Match mode may have long shifts and the rest after them, Tools that wear out, heaps for waste, which burn, and factories made Bigger or Cleaner (#176)",
        "116: where Goods lie in stores every fighter can take an armful from an enemy's tray, Depot or Cart, and what a dead carrier or a lost building or Cart held lies on the ground as crates (#172)",
        "117: a Match mode may slow its fights down, give fighters Packs with meals and a stick when their Magazine is empty, which they fill at Out-trays and Depots, let buildings mend only with Goods from their own trays, and fill Depots at the front with what fighters need first (#173)",
    ];
}
