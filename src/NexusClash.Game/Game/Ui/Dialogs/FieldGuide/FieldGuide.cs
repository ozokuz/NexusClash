using System.Collections.Generic;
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
            "Workers only attack when ordered. Select them and right-click a visible enemy Unit or building, including a Construction site. They deal 5 melee damage each second within 1.25 m of the target’s edge, without spending Ammo or Mana.\n\n"
            + "New Combat units that shoot start with empty Magazines. Select them and press R, or right-click the building that makes what they fire, such as a Munitions Factory or Mana Well, to Rearm from the Stockpile. Melee fighters need no Rearming.\n\n"
            + "A Combat unit whose Magazine runs empty stops. Turn on Auto-rearm (T, or the button on the selection panel) and it rearms by itself, then carries on with its orders.",
            "Combat"),
        new("Attack-move",
            "Ctrl-right-click the ground or the Minimap to Attack-move. Combat units fight visible enemies in range on the way (Combat units first, then Turrets and Arcane Towers, Workers and other buildings), then carry on to the point; Workers just move. "
            + "A Combat unit whose Magazine runs empty on an Attack-move stops and waits, unless Auto-rearm is on: then it rearms and carries on to the point.",
            "Combat"),
        new("Recover near HQ",
            "Idle Units within 8 m of their own HQ’s footprint recover 5 HP per second after five seconds without damage. Move damaged Units back to your HQ and let them go idle.\n\n"
            + "Moving, building, gathering, fighting and waiting to rearm keep Units busy.\n\n"
            + "Completed buildings, including HQs, regain 2.5% of maximum HP per second after five seconds without damage. A new hit restarts the delay.",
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
