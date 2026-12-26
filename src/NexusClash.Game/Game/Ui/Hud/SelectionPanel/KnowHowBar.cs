using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// What research lets the player do with a building, authored in know_how_bar.tscn: whom it shares a crew with, what lies on its shelf, the lock of a wheel, the pressure of a boiler, the
/// bell for a Rush Order, the name of the Master's, where a balloon flies to and what a pipe is for. Whoever sees a building reads how it works; only its player has the controls.
/// </summary>
public sealed partial class KnowHowBar : VBoxContainer
{
    private const int IconWidth = 18;

    [Export] private Label _status = null!;
    [Export] private Control _crewRow = null!;
    [Export] private Label _crewTitle = null!;
    [Export] private OptionButton _partner = null!;
    [Export] private MenuButton _shelf = null!;
    [Export] private Control _buttons = null!;
    [Export] private UiButton _lockButton = null!;
    [Export] private UiButton _pressureButton = null!;
    [Export] private UiButton _rushButton = null!;
    [Export] private UiButton _masterButton = null!;

    /// <summary>What the list of partners offers, below its first line, which is for none.</summary>
    private readonly List<EntityId> _partners = [];
    private readonly List<DefinitionId> _goods = [];
    private BuildingView? _building;
    private MatchController? _match;

    public string StatusText => Visible && _status.Visible ? _status.Text : string.Empty;
    public OptionButton Partner => _partner;
    public MenuButton Shelf => _shelf;
    public UiButton LockButton => _lockButton;
    public UiButton PressureButton => _pressureButton;
    public UiButton RushButton => _rushButton;
    public UiButton MasterButton => _masterButton;

    /// <summary>The buildings it offers to share a crew with.</summary>
    public IReadOnlyList<EntityId> Partners => _crewRow.Visible ? _partners : [];

    public override void _Ready()
    {
        UiKit.AddTooltip(_partner, () => new TooltipContent
        {
            Title = LinkRule == null ? "Share a crew" : "Where the balloon flies",
            Body = LinkRule == null ? "One crew serves both and walks to where there are Goods to work on. Only one of the two works at a time."
                : "One balloon goes to and fro between two Masts. A Mast that is joined to another one leaves that when you pick it.",
        });
        UiKit.AddTooltip(_shelf, () => new TooltipContent
        {
            Title = LinkRule?.Kind == LinkKind.Pipe ? "What flows through it" : "Goods on the shelf",
            Body = LinkRule?.Kind == LinkKind.Pipe ? "One Good for as long as the pipe lies: it can't be changed later." : LinkRule != null
                ? "Haulers bring the Goods you pick, and they go over to where there are fewer. Both ends hold the same ones." : "Haulers fill it with the Goods you pick, and take away what you no longer want there.",
        });
        UiKit.AddTooltip(_lockButton, () => new TooltipContent
        {
            Title = IsLocked ? "Let it turn" : "Lock the wheel",
            Body = "A locked wheel drives nothing. In a Storm a wheel that isn't locked runs wild and breaks what stands beside it.",
        });
        UiKit.AddTooltip(_pressureButton, () => new TooltipContent
        {
            Title = WantsRed ? "Back into the green" : "Into the red",
            Body = "In the red it burns more, and all it drives works faster. Each minute up there may crack it, and a cracked boiler blows up with all around it.",
        });
        UiKit.AddTooltip(_rushButton, () => new TooltipContent
        {
            Title = "Rush Order",
            Body = $"For {KnowHowText.Clock(Rule<RushOrders>()?.Seconds ?? 0)} all your haulers, Carts and idle Workers serve only this, and take what it needs even from your other buildings.",
            Warning = _rushButton.Interactable ? null : "Again after the next Storm",
        });
        UiKit.AddTooltip(_masterButton, () => new TooltipContent
        {
            Title = IsMasters ? "Take the Master's sign down" : "Name it the Master's",
            Body = Rule<MasterWorks>() is MasterWorks rule
                ? $"One of each type. It works at {rule.SpeedPerMille / 10}% speed, and after {KnowHowText.Clock(rule.LearnSeconds)} of work one of the crew makes {rule.Times} pieces of what others make one of. The skill is theirs alone, and leaves with them."
                : string.Empty,
        });
        _shelf.GetPopup().HideOnCheckableItemSelection = false;
        _shelf.GetPopup().IndexPressed += OnShelfPicked;
    }

    /// <summary>Says how <paramref name="building"/> works, and shows what the player can do about that when they <paramref name="controls"/> it. Hides without anything of that.</summary>
    public void Refresh(BuildingView building, MatchController? match, bool controls)
    {
        (_building, _match) = (building, match);
        string status = building.IsRemembered ? string.Empty : string.Join("\n", new[] { KnowHowText.Of(building, match), LinkText.Of(building, match) }.Where(text => text.Length > 0));
        UiKit.SetActive(_status, status.Length > 0);
        UiKit.SetText(_status, status);
        BuildingRecord? record = controls && !building.IsRemembered ? match?.Definitions?.GetBuilding(building.Definition) : null;
        bool isFinished = building.IsUnderConstruction != true;

        if (record != null && isFinished && LinkRule is { Kind: LinkKind.Balloon } balloon)
        {
            FindMasts(balloon);
        }
        else
        {
            FindPartners(record != null && isFinished ? Rule<ShareCrews>() : null);
        }

        UiKit.SetActive(_crewRow, _partners.Count > 0);
        ShowPartners();
        ShelfRecord? shelf = isFinished ? record?.Shelf : null;
        LinkDetail? pipe = record != null && LinkRule?.Kind == LinkKind.Pipe ? LinkEnds.At(match, building)?.Detail : null;
        bool isChoice = pipe is { Good: null, Choices.Count: > 0 };
        UiKit.SetActive(_shelf, shelf != null || isChoice);
        if (isChoice)
        {
            ListGoods(pipe!.Choices);
            _shelf.Text = "Pick what flows through it";
        }
        else
        {
            ShowShelf(shelf);
        }

        DriveRecord? drive = isFinished ? record?.Power?.Drive : null;
        UiKit.SetActive(_lockButton, drive?.Runaway != null);
        _lockButton.Text = IsLocked ? "Let it turn" : "Lock the wheel";
        _lockButton.ThemeTypeVariation = IsLocked ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
        UiKit.SetActive(_pressureButton, drive?.Pressure != null);
        _pressureButton.Text = WantsRed ? "Back into the green" : "Into the red";
        _pressureButton.ThemeTypeVariation = WantsRed ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
        UiKit.SetActive(_rushButton, record != null && building.KnowHow?.RushSeconds == null && Rule<RushOrders>() != null
            && (building.StoreFor(StoreRole.Site) ?? building.StoreFor(StoreRole.InTray) ?? building.StoreFor(StoreRole.Bill)) != null);
        _rushButton.Interactable = match?.LastView?.SideOf(building.Side)?.Research?.Notes?.HasRushed == false;
        UiKit.SetActive(_masterButton, isFinished && record != null && (IsMasters || (Rule<MasterWorks>() != null && match!.Definitions!.IsWorkshop(building.Definition))));
        _masterButton.Text = IsMasters ? "No longer the Master's" : "Name it the Master's";
        _masterButton.ThemeTypeVariation = IsMasters ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
        UiKit.SetActive(_buttons, _lockButton.Visible || _pressureButton.Visible || _rushButton.Visible || _masterButton.Visible);
        UiKit.SetActive(this, status.Length > 0 || _crewRow.Visible || _shelf.Visible || _buttons.Visible);
    }

    /// <summary>Hides the bar and forgets the building.</summary>
    public void Clear()
    {
        (_building, _match) = (null, null);
        UiKit.SetActive(this, false);
    }

    /// <summary>Connected to the list of partners: its first line is for none.</summary>
    public void OnPartnerSelected(int index) => Give(building => MatchOrder.ShareCrew(building.Side, building.Id, index == 0 ? EntityId.None : _partners[index - 1]));

    /// <summary>Connected to the lock of a wheel.</summary>
    public void OnLockPressed() => Give(building => MatchOrder.LockDrive(building.Side, building.Id, !IsLocked));

    /// <summary>Connected to the valve of a boiler.</summary>
    public void OnPressurePressed() => Give(building => MatchOrder.SetPressure(building.Side, building.Id, !WantsRed));

    /// <summary>Connected to the bell.</summary>
    public void OnRushPressed() => Give(building => MatchOrder.Rush(building.Side, building.Id));

    /// <summary>Connected to the sign of the Master's.</summary>
    public void OnMasterPressed() => Give(building => MatchOrder.NameMaster(building.Side, building.Id, !IsMasters));

    /// <summary>How what goes between it and another end works; null for a building that is no end of a link.</summary>
    private LinkRecord? LinkRule => _building is BuildingView building ? _match?.Definitions?.GetBuilding(building.Definition).KnowHow?.Link : null;

    private bool IsMasters => _building?.KnowHow?.MasterPercent != null;
    private bool IsLocked => _building?.KnowHow?.IsLocked == true;
    private bool WantsRed => _building?.KnowHow?.Pressure?.WantsRed == true;

    private T? Rule<T>()
        where T : CardEffect => _building is BuildingView building ? _match?.EffectOf<T>(building.Side) : null;

    private void OnShelfPicked(long index)
    {
        DefinitionId good = _goods[(int)index];
        Give(building => MatchOrder.StockShelf(building.Side, building.Id, good, building.StoreFor(StoreRole.Shelf)?.Limits[good] is null or 0));
    }

    /// <summary>The buildings close enough to share a crew with, the nearest first. The match has the last word.</summary>
    private void FindPartners(ShareCrews? rule)
    {
        List<EntityId> found = [];
        if (rule != null && _building is BuildingView here && _match is { LastView: MatchView view } && MakesThings(here))
        {
            float reach = rule.ReachCells * BuildGrid.CellSize;
            found.AddRange(view.Buildings
                .Where(each => each.Id != here.Id && each.Side == here.Side && MakesThings(each) && (each.Detail?.Interior == null) == (here.Detail?.Interior == null) && Gap(here, each) <= reach + 0.01f)
                .OrderBy(each => Gap(here, each)).ThenBy(each => each.Id.Value).Select(each => each.Id));
        }

        Offer(found, "Crew", "Its own crew", "With");
    }

    /// <summary>The Masts of its player that a balloon could fly to from here, the nearest first.</summary>
    private void FindMasts(LinkRecord rule)
    {
        BuildingView here = _building!;
        Offer([.. _match!.LastView!.Buildings
            .Where(each => each.Id != here.Id && each.Side == here.Side && each.Definition == here.Definition && each.IsUnderConstruction != true && Apart(here, each) <= rule.Longest)
            .OrderBy(each => Apart(here, each)).ThenBy(each => each.Id.Value).Select(each => each.Id)], "Flies", "Nowhere", "To");

        static float Apart(BuildingView a, BuildingView b) => new Vector2(a.Position.X - b.Position.X, a.Position.Z - b.Position.Z).Length();
    }

    private void Offer(List<EntityId> found, string title, string none, string with)
    {
        if ((!found.SequenceEqual(_partners) || _crewTitle.Text != title) && !_partner.GetPopup().Visible)
        {
            _crewTitle.Text = title;
            _partners.Clear();
            _partners.AddRange(found);
            _partner.Clear();
            _partner.AddItem(none);
            foreach (EntityId id in _partners)
            {
                _match!.LastView!.TryGetBuilding(id, out BuildingView each);
                _partner.AddItem($"{with} the {_match.Config.Buildings.GetDisplayName(each.Definition)}, {LineRow.Whereabouts(_building!, each)}");
            }
        }
    }

    private void ShowPartners()
    {
        EntityId now = _building == null ? EntityId.None
            : LinkRule == null ? _building.KnowHow?.Partner ?? EntityId.None
            : LinkEnds.At(_match, _building)?.Detail is LinkDetail link ? (link.A == _building.Id ? link.B : link.A) : EntityId.None;
        int chosen = now.IsNone ? 0 : _partners.IndexOf(now) + 1;
        if (_partner.ItemCount > 0 && _partner.Selected != chosen && !_partner.GetPopup().Visible)
        {
            _partner.Selected = chosen;
        }
    }

    private void ShowShelf(ShelfRecord? shelf)
    {
        if (shelf == null || _match == null)
        {
            return;
        }

        ListGoods(_match.Config.Goods.ButPapers);
        PopupMenu menu = _shelf.GetPopup();
        int chosen = 0;
        for (int i = 0; i < _goods.Count; i++)
        {
            bool isOn = _building!.StoreFor(StoreRole.Shelf)?.Limits[_goods[i]] > 0;
            chosen += isOn ? 1 : 0;
            menu.SetItemChecked(i, isOn);
        }

        _shelf.Text = chosen == 0 ? "Pick Goods for its shelf" : $"Goods on its shelf: {chosen} of {shelf.Goods}";
    }

    private void ListGoods(IReadOnlyList<DefinitionId> offered)
    {
        if (_goods.SequenceEqual(offered))
        {
            return;
        }

        PopupMenu menu = _shelf.GetPopup();
        MatchGoods goods = _match!.Config.Goods;
        _goods.Clear();
        _goods.AddRange(offered);
        menu.Clear();
        foreach (DefinitionId good in _goods)
        {
            menu.AddIconCheckItem(goods.GetIcon(good), goods.GetDisplayName(good));
            menu.SetItemIconMaxWidth(menu.ItemCount - 1, IconWidth);
        }
    }

    private bool MakesThings(BuildingView building) => !building.IsRemembered && building.IsUnderConstruction != true && _match?.Definitions?.GetBuilding(building.Definition) is { } record
        && (record.IsAutomaticFactory || record.IsProductionBuilding) && record.Power?.Drive == null && record.Power is null or { Makes: 0 };

    /// <summary>How far apart two buildings stand, from wall to wall.</summary>
    private static float Gap(BuildingView a, BuildingView b)
    {
        System.Numerics.Vector2 half = (a.Footprint + b.Footprint) * 0.5f;
        float x = Mathf.Max(0f, Mathf.Abs(a.Position.X - b.Position.X) - half.X);
        float z = Mathf.Max(0f, Mathf.Abs(a.Position.Z - b.Position.Z) - half.Y);
        return new Vector2(x, z).Length();
    }

    private void Give(System.Func<BuildingView, MatchOrder> orderFor)
    {
        if (_building is BuildingView building)
        {
            HudOrders.Give(this, _match, orderFor(building));
        }
    }
}
