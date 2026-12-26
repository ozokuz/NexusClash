using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Factions;
using NexusClash.Match;
using NexusClash.Ui.Dialogs.Controls;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;

namespace NexusClash.Ui.Dialogs.FieldGuide;

/// <summary>
/// The scene's Field Guide, opened from the title or pause menu. Its card is authored in
/// field_guide.tscn; the pages fill it with copy and the illustrations from
/// res://Game/Ui/Dialogs/FieldGuide/*.png. Between the pages about every Faction stands one for each
/// Faction, from its <see cref="FactionDefinition.GuidePage"/>.
/// </summary>
public sealed partial class FieldGuide : CanvasLayer
{
    public const int SortingOrder = 58;
    public const string ScenePath = "res://Game/Ui/Dialogs/FieldGuide/field_guide.tscn";
    private const string ImageFolder = "res://Game/Ui/Dialogs/FieldGuide/";

    public new event System.Action<bool>? VisibilityChanged;

    /// <summary>One page; its picture is loaded when it is shown. Numbers of the match rules, and of the first Faction where most have the same, go into its body as <see cref="DataText"/> says.</summary>
    private sealed record Page(string Title, string Body, string Image = "", Texture2D? Picture = null);

    /// <summary>The pages about giving Orders, before those of the Factions.</summary>
    private static readonly Page[] _firstPages =
    [
        new("Objective and arena",
            "Objective: protect your HQ while building an economy and Combat units to destroy the enemy HQ. "
            + "Destroying the enemy HQ wins the match; losing your own HQs means defeat (you may build one more HQ).\n\n"
            + "The Host picks a Faction for every Seat in Match setup, and each has a page of its own in this guide. "
            + "Most start with an HQ, a few Workers and a Stockpile of {OpeningGoods.wood} Wood, {OpeningGoods.ore} Ore, {OpeningGoods.crystal} Crystal and 0 Metal.\n\n"
            + "Pan with WASD or the arrow keys, zoom with the mouse wheel, press Space to center on your selection (or your HQ when nothing is selected), or click the Minimap. Explore to reveal enemies in current friendly sight.",
            "Arena"),
        new("Match modes and worlds",
            "Match setup asks for a Match mode and an Environment. In Short Combat you gather, build an army and destroy every enemy HQ. In Short Economy nobody fights: you trade, and buy the other Sides out. It has a page of its own in this guide. Long Combined is still being built.\n\n"
            + "The Environment is the world the match takes place in, and decides which Deposits its Map has. The Forest World has Wood, Ore and Crystal. On the Mineral Planet petrified trees stand where Wood would, and Workers need longer to cut them.\n\n"
            + "The Mineral Planet also has Gas Vents. In Short Combat nobody gathers from them, but a building that makes Metal or Scrap may stand on one if it covers it whole. There it needs no Wood to run. The placement preview shows what it would make.",
            "MineralPlanet"),
        new("Select Units and give orders",
            "Left-click a friendly Unit or building to select it. Drag a box to select several Units. "
            + "Hold Shift to add to your selection, or Shift-click a Unit to toggle it.\n\n"
            + "Right-click the ground or the Minimap to move selected Units. Right-click a building or enemy to give an order based on the target. "
            + "Hold Shift while you right-click to queue the order after the current one; an order without Shift replaces them all. "
            + "Nothing can be queued after Assign to Station or Crew, since those last until told otherwise.",
            "Orders"),
        new("Find Units again",
            "Press Ctrl and a digit to save the selection as a Command group, Shift and the digit to add to it, and the digit to select it again. Press the digit twice to center the camera on the group.\n\n"
            + "The Idle counts at the top left show Units with nothing to do; click one to select them. Press I to jump to the next Idle Unit, or Shift+I to select them all.\n\n"
            + "Press F1 any time during play for the Controls reference.",
            "Orders"),
        new("Place and build your first Stations",
            "Build a Wood Station (B 1), then an Ore Station (B 2). Pick them from the Build bar, or press B and the digit, and place each near matching Deposits in friendly sight. "
            + "Left-click a valid preview to spend Wood and Ore and place the site. Esc cancels placement.\n\n"
            + "Select Workers and right-click a friendly Construction site to start or resume work. Extra Workers speed it up.\n\n"
            + "Waiting for Worker means nobody is in reach. The site keeps its progress and damage while work is paused.",
            "Construction"),
        new("Assign to Station or Deliver Cargo",
            "Select Workers and right-click a finished friendly Resource Station to Assign to Station. They repeatedly gather from nearby Deposits and unload into the Stockpile. Split the opening Workers between Wood and Ore.\n\n"
            + "Alt-right-click a finished friendly Station to Deliver Cargo once. Workers with matching cargo unload and go idle.\n\n"
            + "When you switch a Worker to a different resource, it unloads its current cargo at the closest reachable matching Station before starting the new job.",
            "StationOrders"),
        new("Factories with several recipes",
            "Some factories know more than one recipe, such as those that may stand on a Gas Vent. Select the factory to see a card for each, with what it takes and makes, and click one to switch.\n\n"
            + "The batch in the machine is lost, and the factory stands still for a while before it starts the new recipe. Everyone who sees the factory sees what it is switching to.\n\n"
            + "A recipe for a Deposit runs only where the factory stands on one.",
            "MineralPlanet"),
        new("What the longer modes add",
            "In Short Combat every Deposit runs out, so build new Stations further out in time. Short Economy differs, and so will Long Combined.\n\n"
            + "There living Deposits such as Wood and Berries grow back, faster while enough is left. An emptied one stays gone for a long while, then comes back small if nothing stands in its place. Water and Gas never run out, but give only so much a minute.\n\n"
            + "There are also many more Goods, from Stone and Coal to Tools and Medicine, and buildings to make them that every Faction may place. The Stockpile groups them by how much work is in them.\n\n"
            + "Grey Units and buildings are neutral: they belong to no Side. Click a neutral Unit to read what it does. Your Units leave it alone until it attacks your Team or you order them to attack. No Map has any yet.",
            "StationOrders"),
        new("Goods in Long Combined",
            "There is no Stockpile: every Good lies somewhere. The HQ and Depots hold a mix. A factory works from its In-tray, puts what it makes in its Out-tray, and stops when that is full. A Station has only an Out-tray. The numbers at the top are your totals.\n\n"
            + "Placing a building is free, but its Goods have to be brought to the site. Right-click a site with Workers selected: they bring what it lacks, then build.\n\n"
            + "Alt-right-click a building to have Workers carry Goods to it. On a Depot they clear the fullest Out-trays, and on a Station they bring its Goods to the nearest Depot.\n\n"
            + "Select a factory to choose Lean, Normal or Hoard trays. Goods in a building that is destroyed are lost.",
            "Construction"),
        new("Short Economy",
            "Nobody fights here. Earn more than the others, then buy them out.\n\n"
            + "Almost every building needs a Claim. Place one, and a Worker sets a stake there and builds once you can pay. For more Claims, raise a Charter at your HQ or buy a building that somebody has for sale.\n\n"
            + "Click a Good in the Market on the left to trade it. Every sale lowers its price for a while, so vary what you sell. A line under the Good trades for you at your price. Your Units use up Goods at every settlement, as the top strip shows.\n\n"
            + "On the right are each Side’s Worth and ten Shares. Holding more than half starts a Final Call. Unless somebody takes one back in time, that Side becomes the buyer’s Branch. Each call others stop leaves less time for the next. Buy out every rival to win. At the Closing Bell the highest Worth wins.",
            "ShortEconomy"),
        new("Schemes and Tells",
            "In Short Economy the Back Market beside the Exchange sells Schemes. You can hold only a few. Click one in the panel at the top, then click what it is for: a building, a Good, a Side or a place.\n\n"
            + "Everybody hears what was sold, but not to whom. Watch whose Worth drops.\n\n"
            + "Most Schemes leave a Tell: a brazier by the door, straw at the Exchange, a lamp at your HQ or a mistake in the news. Click it in time and everyone reads who it was, and they pay you what it cost. Some Schemes you are never told of, so look.\n\n"
            + "Below that panel stands what affects your buildings, and for how long. Click an entry to go there; the Info panel says how to end it. A Watchman guards against the next one.",
            "Schemes"),
        new("Auctions, Patents and shocks",
            "After a while, the Auction House of Short Economy sells a Patent every few minutes, and sometimes a Claim. G bids what is asked. You can’t spend a bid while you lead, and only the winner pays.\n\n"
            + "A Patent is a rule for its owner alone, until the end or until its owner is bought. Hold the mouse over its icon in the panel at the top to read it. Its owner can offer you a licence for Credits.\n\n"
            + "A shock slows some Stations and moves prices for everyone. The forecast names it a while before. Pay to read whether it will be mild or hard, and sell Goods or stock up on what you use in time. What you buy at a moved price sells for no more than it cost.\n\n"
            + "Select a Station that it would slow to put Cover on it for a few Goods. It then works through the shock.",
            "Auctions"),
    ];

    /// <summary>The pages about fighting, after those of the Factions.</summary>
    private static readonly Page[] _lastPages =
    [
        new("Heroes",
            "Build one of your Faction’s Hero buildings and its Hero arrives there. You can have one Hero and one Hero building at a time. A Hero needs no Ammo, Mana or room under the Unit cap.\n\n"
            + "Press H to select your Hero. Z and X use its combat abilities and C its support ability; two more are always on. If an ability needs a target, left-click to cast it, or right-click to cancel.\n\n"
            + "Right-click the Hero building with a hurt Hero to heal {HeroHomeHealPerSecond} HP per second inside.\n\n"
            + "A dead Hero comes back for free after {HeroRespawnSeconds} seconds if its building stands. Select the building to pay for Revive Now instead; the price falls as the time runs down.",
            "Heroes"),
        new("Attack and rearm",
            "Workers only attack when ordered. Select them and right-click a visible enemy Unit or building, including a Construction site. They fight in melee, without spending Ammo or Mana.\n\n"
            + "New Combat units that shoot start with empty Magazines. Select them and press R, or right-click the building that makes what they fire, such as a Munitions Factory or Mana Well, to Rearm from the Stockpile. Melee fighters need no Rearming.\n\n"
            + "A Combat unit whose Magazine runs empty stops. Turn on Auto-rearm (T, or the button on the selection panel) and it rearms by itself, then carries on with its orders.",
            "Combat"),
        new("Attack-move",
            "Ctrl-right-click the ground or the Minimap to Attack-move. Combat units fight visible enemies in range on the way (Combat units first, then Turrets and Arcane Towers, Workers and other buildings), then carry on to the point; Workers just move. "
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
    [Export] private Label _body = null!;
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
    public Label PageBodyLabel => _body;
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

    private void AddPages(Page[] pages)
    {
        foreach (Page page in pages)
        {
            string body = DataText.Fill(page.Body, MatchConfig.LoadDefaultRules());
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
        _body.Text = page.Body;
        _pageCount.Text = $"{index + 1} / {_pages.Count}";
        _screenshot.Texture = page.Picture ?? UiIcons.LoadTexture(ImageFolder + page.Image.ToSnakeCase() + ".png");
        _screenshot.Visible = _screenshot.Texture != null;
        _previous.Interactable = index > 0;
        _next.Interactable = index < _pages.Count - 1;
    }
}
