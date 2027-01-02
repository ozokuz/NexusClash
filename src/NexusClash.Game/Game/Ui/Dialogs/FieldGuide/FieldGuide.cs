using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Factions;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Ui.Dialogs.Controls;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;

namespace NexusClash.Ui.Dialogs.FieldGuide;

/// <summary>
/// The scene's Field Guide, opened from the title or pause menu. Its card is authored in
/// field_guide.tscn; the pages fill it with copy and the illustrations from
/// res://Game/Ui/Dialogs/FieldGuide/*.png. Between the pages about every Faction stands one for each
/// Faction, from its <see cref="FactionDefinition.GuidePage"/>, and a world with its own <see cref="World.Environments.EnvironmentDefinition.GuidePage"/> has one before those.
/// </summary>
public sealed partial class FieldGuide : CanvasLayer
{
    public const int SortingOrder = 58;
    public const string ScenePath = "res://Game/Ui/Dialogs/FieldGuide/field_guide.tscn";
    private const string ImageFolder = "res://Game/Ui/Dialogs/FieldGuide/";

    /// <summary>The picture of a page whose own one isn't made yet.</summary>
    private const string NoPicture = "NoPicture";

    public new event System.Action<bool>? VisibilityChanged;

    /// <summary>
    /// One page; its picture is loaded when it is shown. Numbers of the match rules, and of the first Faction where most have the same, go into its body as <see cref="DataText"/> says,
    /// and those of a mode, a world, a Faction or a building after its name in <see cref="NumbersOf"/>.
    /// </summary>
    private sealed record Page(string Title, string Body, string Image = "", Texture2D? Picture = null);

    /// <summary>The pages about giving Orders, before those of the Factions.</summary>
    private static readonly Page[] _firstPages =
    [
        new("Objective and arena",
            "Objective: protect your HQ while building an economy and Combat units to destroy the enemy HQ. "
            + "Destroying the enemy HQ wins the match; losing your own HQs means defeat (you may build one more HQ).\n\n"
            + "The Host picks a Faction for every Seat in Match setup, and each has a page of its own in this guide. "
            + "Most start with an HQ, a few Workers and a Stockpile of {OpeningGoods.wood} Wood, {OpeningGoods.ore} Ore, {OpeningGoods.crystal} Crystal and 0 Metal.\n\n"
            + "Pan with {key:camera_pan_up} {key:camera_pan_left} {key:camera_pan_down} {key:camera_pan_right} or at the edges of the screen, and zoom with {key:camera_zoom_in} and {key:camera_zoom_out}. Hold {keys:camera_drag} to drag the view with the mouse, or to rotate it by scrolling. Press {key:camera_center_hq} to center on your selection, or your HQ when nothing is selected, and hold it to follow. Explore to reveal enemies in current friendly sight.",
            "Arena"),
        new("Match modes and worlds",
            "Match setup asks for a Match mode and an Environment. In Short Combat you gather, build an army and destroy every enemy HQ. In Short Economy nobody fights: you trade, and buy the other Sides out. It has a page of its own in this guide. Long Combined is a match about a colony and its roads; it has several pages here. It isn’t finished, so only the debug menu ({key:toggle_debug_menu}) starts it.\n\n"
            + "The Environment is the world the match takes place in, and decides which Deposits its Map has. The Forest World has Wood, Ore and Crystal. On the Mineral Planet petrified trees stand where Wood would, and Workers need longer to cut them.\n\n"
            + "The Mineral Planet also has Gas Vents. In Short Combat nobody gathers from them, but a building that makes Metal or Scrap may stand on one if it covers it whole. There it needs no Wood to run. The placement preview shows what it would make.",
            "MineralPlanet"),
        new("Select Units and give orders",
            "Left-click a friendly Unit or building to select it. Drag a box to select several Units. "
            + "Hold {key:modifier_add} to add to your selection, or to toggle the Unit you click.\n\n"
            + "Right-click the ground or the Minimap to move selected Units. Right-click a building or enemy to give an order based on the target. "
            + "Hold {key:modifier_add} while you right-click to queue the order after the current one; an order without it replaces them all. "
            + "Nothing can be queued after Assign to Station or Crew, since those last until told otherwise.",
            "Orders"),
        new("Find Units again",
            "In combat mode the keys {key:command_group_1} to {key:command_group_0} are your Command groups. Hold {key:modifier_attack_move} and press one to save the selection there, or {key:modifier_add} to add to it. Press the key alone to select the group again, and twice to center the camera on it.\n\n"
            + "The Idle counts at the top left show Units with nothing to do; click one to select them. Press {key:find_idle_units} to jump to the next Idle Unit, and hold {key:modifier_add} with it to select them all.\n\n"
            + "Press {key:toggle_controls} any time during play for the Controls reference.",
            "Orders"),
        new("Place and build your first Stations",
            "Build a Wood Station, then an Ore Station. Click them in the Build bar, or press {key:building_mode} for building mode and then the key on the card. Place each near matching Deposits in friendly sight. "
            + "Left-click a valid preview to spend Wood and Ore and place the site. Right-click cancels placement.\n\n"
            + "Select Workers and right-click a friendly Construction site to start or resume work. Extra Workers speed it up.\n\n"
            + "Waiting for Worker means nobody is in reach. The site keeps its progress and damage while work is paused.",
            "Construction"),
        new("Assign to Station or Deliver Cargo",
            "Select Workers and right-click a finished friendly Resource Station to Assign to Station. They repeatedly gather from nearby Deposits and unload into the Stockpile. Split the opening Workers between Wood and Ore.\n\n"
            + "Hold {key:modifier_other_order} and right-click a finished friendly Station to Deliver Cargo once. Workers with matching cargo unload and go idle.\n\n"
            + "When you switch a Worker to a different resource, it unloads its current cargo at the closest reachable matching Station before starting the new job.",
            "StationOrders"),
        new("Clearing trees and rocks",
            "In some worlds trees or rocks cover much of the Map and close the way. Workers can take them away: select some, press {key:clear_ground} or the button on the selection panel, and click a tree or a rock, or drag over an area. "
            + "They start at the edge and work inwards. The count is of what you know; they go on as they discover more. Hold {key:modifier_add} to queue it.\n\n"
            + "You can place buildings and draw roads on trees and rocks too. The hint says how many are in the way and how long that takes. The Workers of the site clear it first, then build. Deep in a closed wood they cut a way there too, which is marked and counted with the rest.\n\n"
            + "Each Worker keeps the first load. In Short Combat the rest is lost; in the longer modes it lies there for a few minutes, for anyone to gather.",
            "StationOrders"),
        new("Clearing with a brush",
            "While you choose what to clear, {key:clear_brush} gives you a brush, and gives you the area back. Hold the left button and paint over trees and rocks. {key:clear_brush_smaller} and {key:clear_brush_larger} change its size.\n\n"
            + "Hold {key:modifier_add} to paint a further stroke, which your Workers clear after the first.\n\n"
            + "What your Team is about to clear for an order, a building or a road stays marked until it is gone or that is cancelled, whoever is selected.",
            "StationOrders"),
        new("Trees that come back",
            "In Short Economy and Long Combined a felled tree of a wood leaves a stump, and in time the tree comes back. Rocks never do, and in Short Combat nothing does.\n\n"
            + "It never comes back on a path in use. The stump's time starts again whenever anybody on foot passes it, friend or enemy. Roads, buildings and stakes keep their ground free for good.\n\n"
            + "Point at a stump to read how long it takes. Shortly before the tree is back, a shoot shows beside it.",
            "StationOrders"),
        new("Factories with several recipes",
            "Some factories know more than one recipe, such as those that may stand on a Gas Vent. Select the factory to see a card for each, with what it takes and makes, and click one to switch.\n\n"
            + "The batch in the machine is lost, and the factory stands still for a while before it starts the new recipe. Everyone who sees the factory sees what it is switching to.\n\n"
            + "A recipe for a Deposit runs only where the factory stands on one.",
            "MineralPlanet"),
        new("What the longer modes add",
            "In Short Combat every Deposit runs out, so build new Stations further out in time. Short Economy and Long Combined differ.\n\n"
            + "There living Deposits such as Berries grow back, faster while enough is left. An emptied one stays gone for a long while, then comes back small if nothing stands in its place. Water and Gas never run out, but give only so much a minute.\n\n"
            + "There are also many more Goods, from Stone and Coal to Tools and Medicine, and buildings to make them that every Faction may place. {key:toggle_stock} lists them by the work in them.\n\n"
            + "Grey Units and buildings are neutral: they belong to no Side. Click a neutral Unit to read what it does. Your Units leave it alone until it attacks your Team or you order them to attack. No Map has any yet.",
            "StationOrders"),
        new("Long Combined: where Goods lie",
            "There is no Stockpile: every Good lies somewhere, and somebody has to carry it. At the top are your totals, and {key:toggle_stock} lists all. The HQ and Depots hold a mix, up to a limit for each Good.\n\n"
            + "A factory works from its In-tray and puts what it makes in its Out-tray. A Station has only an Out-tray. When that is full, the work stops. Select it to choose Lean, Normal or Hoard trays: more lasts longer, but is lost if the building falls.\n\n"
            + "Placing a building is free, but its Goods have to be brought to the site. The last short walk sorts itself out: idle Workers near an HQ or Depot become its haulers and serve every building in its circle. An Order takes a hauler away until it is idle there again.\n\n"
            + "To help by hand, right-click a site with Workers: they bring what it lacks, then build. Hold {key:modifier_other_order} and right-click a building to only carry Goods.",
            "Construction"),
        new("Long Combined: the first minutes",
            "1. Place a Station for Wood (on the Mineral Planet for Petrified Wood) and one for Ore close to the HQ, and give each a Worker or two. Leave two Workers idle: they haul.\n\n"
            + "2. Clankers: drag a Dirt road from the HQ to every building, as Robots carry only on roads. The others need none yet.\n\n"
            + "3. Get more Workers before anything else. For Clankers that is a Robot Factory, then a Metal Factory, as a Robot takes Metal and Crystal. For the others it is a House: people come by themselves while there is Housing.\n\n"
            + "If two sites want the same Wood, press Give First call on the one that matters. Haulers fill it first, and everything else waits.",
            "LongFirstMinutes"),
        new("Long Combined: the colony grows",
            "4. Then build what makes Metal, and send Workers in if it needs a crew. It burns Wood too, so keep somebody at the trees. On the Mineral Planet a furnace may start out set to Gas: click the card with a fuel you have.\n\n"
            + "5. Next come a Sawmill, a Stone Station, food for the living and a Toolmaker. Stone and Planks pay for your first Depot, and Tools for a Cart Yard.\n\n"
            + "6. When a Deposit is used up, or you need Clay, Coal or Crystal from further away, build a Depot there and a road to it. Never leave the HQ without idle Workers: add haulers in its panel when Goods lie around, up to {Colony.Stores.MaxHaulers}.\n\n"
            + "The HQ takes only so much of each Good, so a Station that says full is no trouble. Send its Workers where something is missing.",
            "LongStandstill"),
        new("Long Combined: why has it stopped?",
            "A building that stands still has one small sign. Amber wants something from you. Grey will pass, or you wanted it so: a Station that says full only means that the HQ has enough.\n\n"
            + "Select the building to read the whole reason, from what is missing to who should bring it. Show moves the camera there, and a button such as Add a hauler does what would help. A notice names the worst cause. {key:toggle_standstills} lists them all; click one to go there.\n\n"
            + "The most common ones: no idle Worker to haul, no road for Robots, no crew inside, an Out-tray nobody empties, or a building in no Depot’s circle.\n\n"
            + "Hold {key:show_flow} for the flow view. Buildings turn grey, Goods become dots on the roads, and crossings turn yellow and red where Carts wait.",
            "LongStandstill"),
        new("Long Combined: roads",
            "Roads are on the Logistics page of the build bar. Drag one from door to door; Workers lay it piece by piece.\n\n"
            + "Dirt roads cost only work, except for Clankers, who pay a little Ore and have them at once. Paved roads take a Stone or Brick a cell and are faster. Rail-bed is the fastest for Carts, but nobody can walk across it except at a crossing: draw a road straight over it.\n\n"
            + "One Cart at a time passes a crossing. If they jam, move the crossing, build a way around it, or put up a Right of way sign.\n\n"
            + "Everyone can use a road or tear it up, enemies too. Think about where a good one leads.",
            "LongRoads"),
        new("Long Combined: Depots, Carts and Lines",
            "Haulers don’t leave their circle. Further out, build a Depot and join it to the HQ with a road. Where circles overlap, a building belongs to the nearest Depot.\n\n"
            + "Drag a Line from one Depot to the other, or start it with Draw a line from here. Choose its Good, how many Carts drive, and what they bring back. Without that they come back empty.\n\n"
            + "Each Cart takes {Colony.Carts.Capacity} Goods and one idle Worker to pull it. You start with one Cart, and a Cart Yard makes more and mends broken ones.\n\n"
            + "With the Keep slider a Depot holds back some of a Good from its Lines, for the buildings around it.",
            "LongRoads"),
        new("Long Combined: power and batteries",
            "Machines of the Clankers stand still without power. A living crew works without, but with power half of it is enough.\n\n"
            + "Generators make power while they burn fuel. Pylons carry it: each reaches the next and feeds what stands close. The Clanker HQ makes {hq.Power.Makes} power for what stands beside it, and a machine uses {Colony.Power.MachineUse}. A Generator that went out needs {Colony.Power.WheelWorkers} Workers at its wheel, so right-click it with them. When power runs short, Rest goes dark first, then Work, and Vital last. You choose the circuit of each building.\n\n"
            + "Robots have batteries for {worker.Battery.WorkSeconds:minutes} minutes of work. At {Colony.Batteries.LowPerMille:permille} they go to a Charging Station or the HQ by themselves. A flat Robot stands where it stopped until another gives it charge: right-click it. Build stations where they work and fight.",
            "LongPower"),
        new("Long Combined: food and raids",
            "Fighters of the living Factions carry a Pack with {Colony.Supply.Meals} meals and eat one every {Colony.Supply.MealSeconds:minutes} minutes. A hungry one attacks slowly and doesn’t recover. They fill it at the HQ or a Depot. For a long fight build a Front Depot near it, and send shots and food there with a Line.\n\n"
            + "Buildings mend only with Goods: Planks, Bricks or Metal.\n\n"
            + "Any fighter can steal. Hold {key:modifier_other_order} and right-click an enemy building or Cart: each takes an armful and carries it home slowly. A notice tells you who is robbed; click it to go there. A thief who dies drops its load as a crate.\n\n"
            + "Crates also lie where a building or Cart was destroyed. Haulers fetch those near them, and anybody can by right-click. After {Colony.Stores.CrateSeconds:minutes} minutes they are gone.",
            "LongRaid"),
        new("Long Combined: waste and faster work",
            "Many factories leave waste such as Slag or Sawdust. Haulers bring it to the Depot, and when that takes no more, the factory stops. Mark a Waste heap nearby (free, on the Logistics page), or build something that uses it: a Generator can burn Sawdust. A heap of Sawdust burns what stands around it, so keep it apart.\n\n"
            + "Three things make a factory faster. A Long shift costs nothing now, but its crew must rest as long afterwards. Tools are used up slowly. Make Bigger costs the building once more and closes it for a while. Make Cleaner leaves no waste instead; you can’t have both.\n\n"
            + "Make Planks, Bricks and Metal first, then Tools and Glass, then Steel and Engines. You win by destroying every enemy HQ.",
            "Production"),
        new("Long Combined: Tiers",
            "An HQ grows from an Outpost to a Settlement, a Town and a Capital. For the Clankers these are Version 1.0 to 4.0. Each lets you have more Units and more to build. A card on the build bar names the Tier that opens it.\n\n"
            + "Select the HQ to read what the next Tier costs and needs, and start it there. Haulers bring this Bill before anything else. For a Settlement it is {Colony.Tiers.Steps.1.Bill.0.Choices.planks} Planks or {Colony.Tiers.Steps.1.Bill.0.Choices.metal} Metal, {Colony.Tiers.Steps.1.Bill.1.Choices.stone} Stone and {Colony.Tiers.Steps.1.Bill.2.Choices.tools} Tools. It also takes one Storm in which nobody was left outside.\n\n"
            + "Then the HQ closes for {Colony.Tiers.UpgradeSeconds} seconds. It feeds, heals and shelters nobody, and every rival hears it. Don’t start this shortly before a Storm.\n\n"
            + "Your people expect more at each Tier. Everyone sees the tower of a Town or a Capital, even through the Fog of war. If you lose the main HQ, a second one takes over one Tier lower.",
            "LongTiers"),
        new("Long Combined: people and their mood",
            "The living need beds and a meal every {Colony.People.MealSeconds:minutes} minutes. New people come while a bed is free. They eat at the HQ, a Depot or a Granary close by; the top strip says for how long there is food. The hungry work at {Colony.People.HungrySpeed:share} of their speed.\n\n"
            + "From Town on they also expect comforts. Put Bread, Clothes or Brandy on the shelf of a Commons near their Houses. What they had for {Colony.People.Mood.HabitCycles} Storms in a row becomes a habit, and they miss it when it runs out.\n\n"
            + "Press {key:toggle_mood} to read what moves their mood. Some show it: a star when Proud, a rain cloud when Grumbling. Proud people arrive {Colony.People.Mood.Steps.3.ArrivalSpeed} times as fast. While they grumble, nobody new comes.\n\n"
            + "In a Walkout {Colony.People.Mood.Steps.0.WalkoutPercent}% stand at your HQ and ask for one thing. Click Bring it, or they leave after {Colony.People.Mood.WishSeconds:minutes} minutes.",
            "LongPeople"),
        new("Long Combined: Robots and what they need",
            "Robots don’t eat, but need three things. The top strip says how they are: Tuned, Fair, Worn or Seized. Click it to read what is missing.\n\n"
            + "Charge: enough pads with power for all of them, at the HQ and at Charging Stations.\n"
            + "A dry place: rain harms them more than people, and stops them for {WithAir.Storm.Hazards.0.ShortSeconds} seconds now and then. A Charging Station keeps {charging_station.Shelter.Places} dry, a Shelter {shelter.Shelter.Places}.\n"
            + "Maintenance: from Version 2.0 on, each uses a Maintenance Kit every {Robots.Needs.2.Seconds:minutes} minutes. The Munitions Factory makes them, and haulers bring them to the Charging Stations.\n\n"
            + "Tuned Robots work {Robots.Mood.Steps.3.WorkSpeed:%} faster. Worn ones squeak and work at {Robots.Mood.Steps.1.WorkSpeed:share} of their speed. If they stay Seized until after a Storm, {Robots.Mood.Steps.0.SeizePercent}% stop where they stand, also on a road, until things are better.",
            "LongRobots"),
        new("Long Combined: the weather",
            "After {Colony.Weather.CalmSeconds:minutes} minutes of Calm comes an Omen of {Colony.Weather.OmenSeconds} seconds, then a Storm of {Colony.Weather.StormSeconds:minutes} minutes. The first Storm has {WithAir.Storm.FirstPercent}% of its force, and each later one {WithAir.Storm.StepPercent}% more, up to {WithAir.Storm.MostPercent}%.\n\n"
            + "In the Omen, ring the bell in the Weather panel {key:toggle_weather}: everyone outside goes to the nearest free place, and afterwards back to work. The HQ has {Colony.Weather.HqPlaces} places and a Shelter {shelter.Shelter.Places}. A crew is safe where it works. Those left outside are hurt and have to rest; an Infirmary makes that faster.\n\n"
            + "In the Forest World, rain harms whoever is out and turns Dirt roads to mud, but not Paved ones. Lightning Rods take the lightning. The Omen marks the lee on the ground, behind high ground, halls and groups of trees: no Storm gets there.\n\n"
            + "A Weather Vane with a Worker in it tells you {weather_vane.ForecastSeconds} seconds before the others.",
            "LongWeather"),
        new("Long Combined: a world without air",
            "On the Mineral Planet the living carry air for {Air.Air.TankSeconds:minutes} minutes, and breathe again at an HQ, a Depot or a home. They turn back in time, unless you click Go on in their panel. Without air they soon die. Robots don’t need any.\n\n"
            + "To work further out, build an Air Post. It uses one Ice for every {air_post.AirSupply.Seconds} seconds that somebody breathes there.\n\n"
            + "Most Storms are Flares. They burn everyone who is not in the shade of high ground, a hall, a Depot or a Shelter, and the weakest point of any power network that runs. Switch it off in time.\n\n"
            + "The others are Dust. Only a Watchtower with its lamp lit sees far, and everybody sees it. "
            + "There is no Wood: Petrified Wood takes its place.",
            "LongAir"),
        new("Long Combined: a world of snow",
            "In the Long Frost people need warmth. A Hearth warms the ground round it and burns one Coal every {hearth.Hearth.Seconds} seconds. You start with one. Robots mind no cold.\n\n"
            + "A building where somebody works has to stand in that warmth, or touch a warm one at work. In the cold it works at {Cold.Warmth.ColdPercent}% of its speed, and after {Cold.Warmth.FreezeSeconds} seconds it is frozen shut. A Station for Coal never freezes.\n\n"
            + "In the Cold of a Storm a Hearth burns double, or warms {WithCold.Storm.Hazards.0.HearthPercent}% as far: choose in its panel.\n\n"
            + "Workers cut lanes through the drifts, and every Storm blows some back. On frozen ponds everybody walks at {WithCold.Water.SpeedPercent}% speed. Farms stand only round a hot spring. A Worker beside a woolback shears it for Fibre.",
            "LongFrost"),
        new("Long Combined: a world of wrecks",
            "On the Breaker Fields the Storm brings the Deposits: wrecks fall out of the sky. In the Omen red rings show where each comes down, and what it is. None ever falls on an HQ.\n\n"
            + "A wreck flattens what is under it. People step out {Falling.ComingDeposits.StepOffSeconds} seconds before. In one Storm every player loses a building, or nobody does. Building in a ring is at your own risk.\n\n"
            + "Select Workers, press {key:clear_ground} and click a wreck to take it apart for all there is, and what was inside. Hold {key:modifier_other_order} to tear it instead: far quicker, for half.\n\n"
            + "Metal takes the place of Ore. Salvage Stations bring in Metal and Parts, cargo holds have Wood, and a Purifier makes Water on a foul pool. Scrap heaps close the way until Workers clear them. Tin crabs carry off Metal that lies about.",
            "BreakerFields"),
        new("Long Combined: research",
            "A Technology lets your Side do something new for the rest of the match. Build a Study Hall and send a crew in. Then press {key:toggle_research} for the tree, pick a Technology and click Study now, or Queue for what comes next.\n\n"
            + "The crew makes Knowledge out of its time. When that is enough, haulers bring the Goods it costs, and you know it. What you know is never lost, but if the hall falls, all notes in it are.\n\n"
            + "Most Technologies name a deed, such as to lose Units in a Storm. Once you did it, you have the Breakthrough: what is left to pay costs {Colony.Research.BreakthroughPerMille:permille} less. Deeds count from the first minute, so read them early.\n\n"
            + "Some Technologies are a fork. Begin one, and the other is closed to you for good, with all that needs it. The screen asks you first.",
            "LongResearch"),
        new("Long Combined: more ways to learn",
            "Others hear how much you learn, but only forks and the last Technologies by name. Watch what a rival has from a Technology for {Colony.Research.Hearsay.Seconds} seconds: this Hearsay makes it {Colony.Research.Hearsay.PerMille:permille} cheaper. A second Side saves as much again.\n\n"
            + "A crew can also copy a Paper on what you know, to trade. One brought to your own hall counts as Hearsay. An Archive Vault keeps copies, so your notes survive.\n\n"
            + "A Field Laboratory finds samples at strange places, for your hall. An Observatory with an open dome learns from every Omen and Storm. A Testing Range uses up Ammo, Mana or Engines, loudly.\n\n"
            + "A Great Study Hall studies two Technologies at once, with power and comforts.",
            "LongLearning"),
        new("Long Combined: Industry and Logistics",
            "Swing Crews lets one crew serve two workshops. A Great Wheel drives buildings for nothing, but lock it in a Storm. A Boiler House burns anything, and may crack in the red. A Deep Pit in a used-up Deposit gives a little while Planks come. A Powder Charge blows up a rock.\n\n"
            + "Standard Patterns makes copies cheap, but one badly damaged stops all. A Master’s workshop is slow, with batches twice as big.\n\n"
            + "At Waystations haulers pass Goods on. Tracks are free for Carts, until it rains. Hoists lift Goods up a Cliff, balloons fly them in the Calm, and a pipe brings one that flows. Convoys leave by the clock. "
            + "Buildings around a Common Store share all that is in it. A Rush Order sends everybody to one building, once between two Storms.",
            "LongKnowHow"),
        new("Long Combined: Survival and Exploration",
            "With Ration Cards you choose at the HQ how much everybody gets: Short saves food, a Feast lifts the mood. You can change it only in the Calm.\n\n"
            + "A cellar under a building hides four people. Its hatch stays shut until the Storm is over. A Storm Pole stores Lightning and a Storm Basin rain, but a Worker has to go out and empty them. Or build Lee Walls: behind one, work goes on in the Storm. Look which way the wind blows.\n\n"
            + "A Field Camp shelters eight people anywhere, and gives back all it cost when taken down.\n\n"
            + "The crew of a Sounding Line hears which Deposits lie buried around it, farther away with each strike, and can dig one of them open. Everybody hears the strikes.",
            "LongSurvival"),
        new("Long Combined: living with the Storm",
            "Storm Harvest lets you sow stormweed on any bare ground. It grows only in a Storm and out in the open. When the Storm ends it is ripe, as food or as fuel for a Generator, and rots in a minute or two.\n\n"
            + "A Weather Engine has a lever for each Storm. Bring its Omen at once, hold it back, or make it worse in one half of the Map. Everybody hears who it was.\n\n"
            + "Under a Great Dome there is never a Storm, as long as it has power and isn’t badly damaged.\n\n"
            + "With Stretcher Teams your Units lie wounded instead of dying. Send a Worker before their time runs out: it carries them to a bed or a Field Camp. Medicine makes them whole there, or Parts if they are Robots.",
            "LongStormMasters"),
        new("Long Combined: Statecraft",
            "With Standing Contracts you can promise Goods in an offer. You get half of the price at once, and the Goods are due before the next Storm. If you are late, that Side pays you nothing in advance until you have kept your word often enough.\n\n"
            + "Border Stones draw a line that everybody has on the Map. It keeps nobody out, but you are told who crosses it, and it is remembered whose fighters did so first.\n\n"
            + "After that comes a fork. A Standing Army gives fighters a post at a Road Gate, a Waystation or a Front Depot. They come back to it by themselves and get what they need there, but eat for two.\n\n"
            + "Or call a Citizen Levy at the HQ, once between two Storms: all Workers at home fight for two minutes. Their weapons are empty at first, so keep shots in your stores.",
            "LongStatecraft"),
        new("Long Combined: rivals and neighbours",
            "Paid Ears lets you pay for an ear in a rival’s building that you see. It tells you what lies there and what is made or studied, until somebody finds it. With Letters of Marque your fighters drive an enemy Cart home with its load, while its owner sees where it goes.\n\n"
            + "A Free Port opens a Market Post to all. Any two others can trade there, a part of it stays with you, and nobody can do harm in its circle.\n\n"
            + "At an Assembly Table you call all Sides to a vote on one law. It holds until the next Storm, and everybody hears who breaks it.\n\n"
            + "Daughter Colony makes your second HQ a colony. It begins at the first Tier, and one closed way of a fork can be open there.",
            "LongNeighbours"),
        new("Short Economy",
            "Nobody fights here. Earn more than the others, then buy them out. "
            + "Almost every building needs a Claim. Place one, and a Worker sets a stake there and builds once you can pay. For more Claims, raise a Charter at your HQ or buy a building that somebody has for sale.\n\n"
            + "The small Market ({key:toggle_small_market}) trades what you need first; stars in the whole one ({key:toggle_market}) choose its Goods. Click a Good for lines that trade at your price. Every sale lowers its price for a while, so vary what you sell. Units use up Goods at every settlement.\n\n"
            + "{key:toggle_rivals} shows each Side’s Worth and ten Shares. More than half starts a Final Call. If nobody takes one back in time, that Side becomes a Branch. Each call others stop leaves less time for the next. Buy out every rival to win, or be worth most at the Closing Bell.",
            "ShortEconomy"),
        new("Schemes and Tells",
            "In Short Economy the Back Market beside the Exchange sells Schemes. You can hold only a few. Click one in their panel ({key:toggle_schemes}), then click what it is for: a building, a Good, a Side or a place.\n\n"
            + "Everybody hears what was sold, but not to whom. Watch whose Worth drops.\n\n"
            + "Most Schemes leave a Tell: a brazier by the door, straw at the Exchange, a lamp at your HQ or a mistake in the news. Click it in time and everyone reads who it was, and they pay you what it cost. Some Schemes you are never told of, so look.\n\n"
            + "{key:toggle_effects} lists what affects your buildings, and for how long. Click an entry to go there; the Info panel says how to end it. A Watchman guards against the next one.",
            "Schemes"),
        new("Auctions, Patents and shocks",
            "After a while, the Auction House of Short Economy sells a Patent every few minutes, and sometimes a Claim. Press {key:bid} to bid what is asked. You can’t spend a bid while you lead, and only the winner pays.\n\n"
            + "A Patent is a rule for its owner alone, until the end or until its owner is bought. Hold the mouse over its icon ({key:toggle_deals}) to read it. Its owner can offer you a licence for Credits.\n\n"
            + "A shock slows some Stations and moves prices for everyone. The forecast ({key:toggle_forecasts}) names it a while before. Pay to read how hard it will be, and sell or stock up in time. What you buy at a moved price sells for no more than it cost.\n\n"
            + "Select a Station that it would slow to put Cover on it for a few Goods. It then works through the shock.",
            "Auctions"),
    ];

    /// <summary>The pages about fighting, after those of the Factions.</summary>
    private static readonly Page[] _lastPages =
    [
        new("Heroes",
            "Build one of your Faction’s Hero buildings and its Hero arrives there. You can have one Hero and one Hero building at a time. A Hero needs no Ammo, Mana or room under the Unit cap.\n\n"
            + "Press {key:select_hero} to select your Hero. {key:hero_first_combat} and {key:hero_second_combat} are its combat abilities and {key:hero_support} its support ability; two more are always on. If an ability needs a target, left-click to cast it, or right-click to cancel. With quick cast, in the Controls tab of the Settings, the key alone casts it at the cursor.\n\n"
            + "Right-click the Hero building with a hurt Hero to heal {HeroHomeHealPerSecond} HP per second inside.\n\n"
            + "A dead Hero comes back for free after {HeroRespawnSeconds} seconds if its building stands. Select the building to pay for Revive Now instead; the price falls as the time runs down.",
            "Heroes"),
        new("Attack and rearm",
            "Workers only attack when ordered. Select them and right-click a visible enemy Unit or building, including a Construction site. They fight in melee, without spending Ammo or Mana.\n\n"
            + "New Combat units that shoot start with empty Magazines. Select them and press {key:rearm_combat_units}, or right-click the building that makes what they fire, such as a Munitions Factory or Mana Well, to Rearm from the Stockpile. Melee fighters need no Rearming.\n\n"
            + "A Combat unit whose Magazine runs empty stops. Turn on Auto-rearm with {key:toggle_auto_rearm} or the button on the selection panel, and it rearms by itself, then carries on with its orders.",
            "Combat"),
        new("Attack-move",
            "Hold {key:modifier_attack_move} and right-click the ground or the Minimap to Attack-move. Combat units fight visible enemies in range on the way (Combat units first, then Turrets and Arcane Towers, Workers and other buildings), then carry on to the point; Workers just move. "
            + "A Combat unit whose Magazine runs empty on an Attack-move stops and waits, unless Auto-rearm is on: then it rearms and carries on to the point.",
            "Combat"),
        new("Recover near HQ",
            "Idle Units within {UnitHqHealRange} m of their own HQ’s footprint recover {UnitHqHealPerSecond} HP per second after {RecoveryDelaySeconds} seconds without damage. Move damaged Units back to your HQ and let them go idle.\n\n"
            + "Moving, building, gathering, fighting and waiting to rearm keep Units busy.\n\n"
            + "Completed buildings, including HQs, slowly regain HP after the same time without damage. A new hit restarts the delay.",
            "Recovery"),
    ];

    [Export] private Control _screen = null!;
    [Export] private UiPanel _card = null!;
    [Export] private Label _title = null!;
    [Export] private UiKeyedText _body = null!;
    [Export] private Label _pageCount = null!;
    [Export] private TextureRect _screenshot = null!;
    [Export] private UiButton _previous = null!;
    [Export] private UiButton _next = null!;
    [Export] private UiButton _closeButton = null!;
    private readonly List<Page> _pages = [];
    private int _pageIndex;

    /// <summary>The guide living in <paramref name="context"/>'s tree, if one was opened there.</summary>
    public static FieldGuide? Find(Node? context) => UiGroups.First<FieldGuide>(context, UiGroups.FieldGuide);

    public static bool IsOpenIn(Node? context) => Find(context)?.IsOpen == true;

    public bool IsOpen => _screen != null && _screen.Visible;
    public UiPanel Card => _card;
    public Label PageTitleLabel => _title;
    public UiKeyedText PageBodyLabel => _body;
    public TextureRect ScreenshotRect => _screenshot;
    public UiButton PreviousButton => _previous;
    public UiButton NextButton => _next;
    public UiButton CloseButton => _closeButton;
    public int PageIndex => _pageIndex;
    public int PageCount => _pages.Count;

    /// <summary>Returns the scene's guide, instancing field_guide.tscn under <paramref name="parent"/> the first time.</summary>
    public static FieldGuide Ensure(Node parent) => UiGroups.Ensure<FieldGuide>(parent, UiGroups.FieldGuide, ScenePath);

    public void Open()
    {
        if (IsOpen)
        {
            return;
        }

        ShowPage(0);
        _screen.Visible = true;
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        VisibilityChanged?.Invoke(true);
    }

    public void Close()
    {
        if (!IsOpen)
        {
            return;
        }

        _screen.Visible = false;
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        VisibilityChanged?.Invoke(false);
    }

    public override void _EnterTree()
    {
        _pages.Clear();
        AddPages(_firstPages);
        AddPages([.. MatchConfig.AvailableEnvironments.Where(world => world.GuidePage != null)
            .Select(world => new Page(world.GuidePage!.Title, DataText.Fill(world.GuidePage.Body, world), NoPicture, world.GuidePage.Picture ?? world.Picture))]);
        AddPages([ModifiersPage()]);
        AddPages(WildPages());
        foreach (FactionDefinition faction in MatchConfig.AvailableFactions)
        {
            if (faction.GuidePage is FieldGuidePageDefinition page)
            {
                _pages.Add(new Page(page.Title, DataText.Fill(page.Body, faction), Picture: page.Picture));
            }
        }

        AddPages(_lastPages);
        UiGroups.JoinAsOnly(this, UiGroups.FieldGuide);
    }

    /// <summary>What a page may name: the mode with a colony ("Colony"), the one where nobody fights ("Market"), the Faction with needs of its own ("Robots"), a world with and one without air ("WithAir", "Air"), one where things freeze ("WithCold", and its rules as "Cold"), one where Deposits fall ("Falling"), and each building and Unit by its id.</summary>
    private static List<(string Name, GodotObject Source)> NumbersOf()
    {
        List<(string Name, GodotObject? Source)> named =
        [
            ("Colony", MatchConfig.AvailableModes.FirstOrDefault(mode => mode.Tiers != null)),
            ("Market", MatchConfig.AvailableModes.FirstOrDefault(mode => mode.Glades?.Survey != null)),
            ("Robots", MatchConfig.AvailableFactions.FirstOrDefault(faction => faction.Mood != null)),
            ("WithAir", MatchConfig.AvailableEnvironments.FirstOrDefault(world => world.Storm != null && !world.Modes.Any(mode => mode.Air != null))),
            ("Air", MatchConfig.AvailableEnvironments.SelectMany(world => world.Modes).FirstOrDefault(mode => mode.Air != null)),
            ("WithCold", MatchConfig.AvailableEnvironments.FirstOrDefault(world => world.Modes.Any(mode => mode.Warmth != null))),
            ("Cold", MatchConfig.AvailableEnvironments.SelectMany(world => world.Modes).FirstOrDefault(mode => mode.Warmth != null)),
            ("Falling", MatchConfig.AvailableEnvironments.SelectMany(world => world.Modes).FirstOrDefault(mode => mode.ComingDeposits is { PerStorm: > 0 })),
            .. BuildingCatalog.Default.All.Select(building => (building.Id, (GodotObject?)building)),
            .. UnitCatalog.Default.All.Select(unit => (unit.Id, (GodotObject?)unit)),
        ];
        return [.. named.Where(entry => entry.Source != null).Select(entry => (entry.Name, entry.Source!))];
    }

    /// <summary>What a Host can change about the world of a match, in the first sentence the catalog of worlds has about each: the page has no room for more, and Match setup shows the rest.</summary>
    private static Page ModifiersPage() => new(
        "World modifiers",
        $"In Match setup the Host can change the world of a match, with up to {WorldModifiers.Most} modifiers. Only those are offered that change something in the picked world and Match mode. Point at one there to read more.\n\n"
        + string.Join('\n', (MatchConfig.LoadDefaultRules().EnvironmentCatalog?.Modifiers ?? []).Select(modifier =>
            $"{modifier.DisplayName.Replace(": {0}", string.Empty, System.StringComparison.Ordinal)}: {modifier.Description.Split(". ")[0].TrimEnd('.')}.")),
        NoPicture);

    private void AddPages(Page[] pages)
    {
        List<(string Name, GodotObject Source)> numbers = NumbersOf();
        foreach (Page page in pages)
        {
            string body = numbers.Aggregate(page.Body, (text, entry) => DataText.FillNamed(text, entry.Name, entry.Source));
            body = DataText.Fill(body, MatchConfig.LoadDefaultRules());
            _pages.Add(page with { Body = DataText.Fill(body, MatchConfig.AvailableFactions[0]) });
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!IsOpen || MatchFlowController.Find(this) != null || ControlsOverlay.IsOpenOrJustClosedIn(this))
        {
            return;
        }

        if (@event is InputEventKey key && key.Pressed && !key.Echo && key.Keycode == Key.Escape)
        {
            Close();
            GetViewport()?.SetInputAsHandled();
        }
    }

    private void OnPreviousPressed() => MovePage(-1);
    private void OnNextPressed() => MovePage(1);
    private void OnClosePressed() => Close();

    private void MovePage(int direction)
    {
        int index = _pageIndex + direction;
        if (index < 0 || index >= _pages.Count)
        {
            return;
        }

        ShowPage(index);
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
    }

    private void ShowPage(int index)
    {
        _pageIndex = index;
        Page page = _pages[index];
        _title.Text = page.Title;
        _body.Source = page.Body;
        _pageCount.Text = $"{index + 1} / {_pages.Count}";
        _screenshot.Texture = page.Picture ?? (page.Image == NoPicture ? GD.Load<Texture2D>(ImageFolder + "no_picture.svg") : UiIcons.LoadTexture(ImageFolder + page.Image.ToSnakeCase() + ".png"));
        _screenshot.Visible = _screenshot.Texture != null;
        _previous.Interactable = index > 0;
        _next.Interactable = index < _pages.Count - 1;
    }
}
