using Godot;
using NexusClash.App;
using NexusClash.Ui.Dialogs.Controls;
using NexusClash.Ui.Kit;
using NexusClash.Ui.Screens;

namespace NexusClash.Ui.Dialogs.FieldGuide;

/// <summary>
/// The scene's Field Guide, opened from the title or pause menu. Its card is authored in
/// field_guide.tscn; the 10 pages fill it with copy and the illustrations from
/// res://Game/Ui/Dialogs/FieldGuide/*.png.
/// </summary>
public sealed partial class FieldGuide : CanvasLayer
{
    public const int SortingOrder = 58;
    public const string ScenePath = "res://Game/Ui/Dialogs/FieldGuide/field_guide.tscn";
    private const string ImageFolder = "res://Game/Ui/Dialogs/FieldGuide/";

    public new event System.Action<bool>? VisibilityChanged;

    private static readonly (string Title, string Body, string Image)[] _pages =
    {
        ("Objective and arena",
            "Objective: protect your HQ while building an economy and Combat units to destroy the enemy HQ. "
            + "Destroying the enemy HQ wins the match; losing your own HQs means defeat (you may build one more HQ).\n\n"
            + "The Host picks a Faction for every Seat in Match setup: the Clankers build Robots in factories, and the Elarans Retrain Humans who live in their Housing. "
            + "Both start with an HQ and a Stockpile of 40 Wood, 20 Ore, 8 Crystal and 0 Metal. The Clankers add four Workers and 24 Ammo, the Elarans five Workers and 24 Mana.\n\n"
            + "Pan with WASD or the arrow keys, zoom with the mouse wheel, press Space to center on your selection (or your HQ when nothing is selected), or click the Minimap. Explore to reveal enemies in current friendly sight.",
            "Arena"),
        ("Select Units and give orders",
            "Left-click a friendly Unit or building to select it. Drag a box to select several Units. "
            + "Hold Shift to add to your selection, or Shift-click a Unit to toggle it.\n\n"
            + "Right-click the ground or the Minimap to move selected Units. Right-click a building or enemy to give an order based on the target. "
            + "Hold Shift while you right-click to queue the order after the current one; an order without Shift replaces them all. "
            + "Nothing can be queued after Assign to Station or Crew, since those last until told otherwise.",
            "Orders"),
        ("Find Units again",
            "Press Ctrl and a digit to save the selection as a Command group, Shift and the digit to add to it, and the digit to select it again. Press the digit twice to center the camera on the group.\n\n"
            + "The Idle counts at the top left show Units with nothing to do; click one to select them. Press I to jump to the next Idle Unit, or Shift+I to select them all.\n\n"
            + "Press F1 any time during play for the Controls reference.",
            "Orders"),
        ("Place and build your first Stations",
            "Build a Wood Station (B 1), then an Ore Station (B 2). Pick them from the Build bar, or press B and the digit, and place each near matching Deposits in friendly sight. "
            + "Left-click a valid preview to spend Wood and Ore and place the site. Esc cancels placement.\n\n"
            + "Select Workers and right-click a friendly Construction site to start or resume work. Extra Workers speed it up.\n\n"
            + "Waiting for Worker means nobody is in reach. The site keeps its progress and damage while work is paused.",
            "Construction"),
        ("Assign to Station or Deliver Cargo",
            "Select Workers and right-click a finished friendly Resource Station to Assign to Station. They repeatedly gather from nearby Deposits and unload into the Stockpile. Split the opening Workers between Wood and Ore.\n\n"
            + "Alt-right-click a finished friendly Station to Deliver Cargo once. Workers with matching cargo unload and go idle.\n\n"
            + "When you switch a Worker to a different resource, it unloads its current cargo at the closest reachable matching Station before starting the new job.",
            "StationOrders"),
        ("The Clankers: Robots and Ammo",
            "The Clankers make Robots. Build a Metal Factory to turn Wood and Ore into Metal. "
            + "Add a Crystal Station near Crystal Deposits and assign Workers.\n\n"
            + "Select a finished Robot Factory and use its queue buttons to build Workers and Combat robots from Metal and Crystal.\n\n"
            + "Build a Munitions Factory to turn Metal into Ammo. Keep enough Metal for both Units and Ammo. Turrets fire Ammo from the Stockpile.",
            "Production"),
        ("The Elarans: Humans and Mana",
            "Nobody builds Humans. A new Worker arrives by themselves at each HQ and House while there is room; the Unit cap is your Housing, so build Houses to grow.\n\n"
            + "Build a Smelter to turn Wood and Ore into Metal, then a Barracks. Select Workers, pick Guard or Mage on the selection panel, then right-click the Barracks to Retrain them, or later back for free.\n\n"
            + "A Smelter or Mana Well stands still without a crew: right-click it with up to three Workers selected. A Mage crewing an Arcane Tower doubles its rate of fire.\n\n"
            + "Guards charge nearby enemies and their shields block some shots. Mages fire Mana from range. A Mana Well turns Crystal into Mana; Arcane Towers fire Mana from the Stockpile.",
            "Elarans"),
        ("Heroes",
            "Build one of your Faction’s Hero buildings and its Hero arrives there. You can have one Hero and one Hero building at a time. A Hero needs no Ammo, Mana or room under the Unit cap.\n\n"
            + "Press H to select your Hero. Z and X use its combat abilities and C its support ability; two more are always on. If an ability needs a target, left-click to cast it, or right-click to cancel.\n\n"
            + "Right-click the Hero building with a hurt Hero to heal 20 HP per second inside. Boss Grizzik of the Snaggletooths also gets his walker back there, for the Scrap it still needs.\n\n"
            + "A dead Hero comes back for free after 60 seconds if its building stands. Select the building to pay for Revive Now instead; the price falls as the time runs down.",
            "Heroes"),
        ("Attack and rearm",
            "Workers only attack when ordered. Select them and right-click a visible enemy Unit or building, including a Construction site. They deal 5 melee damage each second within 1.25 m of the target’s edge, without spending Ammo or Mana.\n\n"
            + "New Combat robots and Mages start with empty Magazines. Select them and press R, or right-click a friendly Munitions Factory (Clankers) or Mana Well (Elarans), to Rearm from the Stockpile. Guards need no Rearming.\n\n"
            + "A Combat unit whose Magazine runs empty stops. Turn on Auto-rearm (T, or the button on the selection panel) and it rearms by itself, then carries on with its orders.",
            "Combat"),
        ("Attack-move",
            "Ctrl-right-click the ground or the Minimap to Attack-move. Combat units fight visible enemies in range on the way (Combat units first, then Turrets and Arcane Towers, Workers and other buildings), then carry on to the point; Workers just move. "
            + "A Combat unit whose Magazine runs empty on an Attack-move stops and waits, unless Auto-rearm is on: then it rearms and carries on to the point.",
            "Combat"),
        ("Recover near HQ",
            "Idle Units within 8 m of their own HQ’s footprint recover 5 HP per second after five seconds without damage. Move damaged Units back to your HQ and let them go idle.\n\n"
            + "Moving, building, gathering, fighting and waiting to rearm keep Units busy.\n\n"
            + "Completed buildings, including HQs, regain 2.5% of maximum HP per second after five seconds without damage. A new hit restarts the delay.",
            "Recovery")
    };

    [Export] private Control _screen = null!;
    [Export] private UiPanel _card = null!;
    [Export] private Label _title = null!;
    [Export] private Label _body = null!;
    [Export] private Label _pageCount = null!;
    [Export] private TextureRect _screenshot = null!;
    [Export] private UiButton _previous = null!;
    [Export] private UiButton _next = null!;
    [Export] private UiButton _closeButton = null!;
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
    public int PageCount => _pages.Length;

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
        UiGroups.JoinAsOnly(this, UiGroups.FieldGuide);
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
        if (index < 0 || index >= _pages.Length)
        {
            return;
        }

        ShowPage(index);
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
    }

    private void ShowPage(int index)
    {
        _pageIndex = index;
        (string pageTitle, string pageBody, string imageName) = _pages[index];
        _title.Text = pageTitle;
        _body.Text = pageBody;
        _pageCount.Text = $"{index + 1} / {_pages.Length}";
        _screenshot.Texture = UiIcons.LoadTexture(ImageFolder + imageName.ToSnakeCase() + ".png");
        _screenshot.Visible = _screenshot.Texture != null;
        _previous.Interactable = index > 0;
        _next.Interactable = index < _pages.Length - 1;
    }
}
