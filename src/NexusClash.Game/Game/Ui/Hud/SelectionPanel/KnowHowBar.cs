using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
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
/// bell for a Rush Order, and the name of the Master's. Whoever sees a building reads how it works; only its player has the controls.
/// </summary>
public sealed partial class KnowHowBar : VBoxContainer
{
    private const int IconWidth = 18;

    [Export] private Label _status = null!;
    [Export] private Control _crewRow = null!;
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
            Title = "Share a crew",
            Body = "One crew serves both and walks to where there are Goods to work on. Only one of the two works at a time.",
        });
        UiKit.AddTooltip(_shelf, () => new TooltipContent
        {
            Title = "Goods on the shelf",
            Body = "Haulers fill it with the Goods you pick, and take away what you no longer want there.",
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
        string status = building.IsRemembered ? string.Empty : KnowHowText.Of(building, match);
        UiKit.SetActive(_status, status.Length > 0);
        UiKit.SetText(_status, status);
        BuildingRecord? record = controls && !building.IsRemembered ? match?.Definitions?.GetBuilding(building.Definition) : null;
        bool isFinished = building.IsUnderConstruction != true;

        FindPartners(record != null && isFinished ? Rule<ShareCrews>() : null);
        UiKit.SetActive(_crewRow, _partners.Count > 0);
        ShowPartners();
        ShelfRecord? shelf = isFinished ? record?.Shelf : null;
        UiKit.SetActive(_shelf, shelf != null);
        ShowShelf(shelf);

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

        if (!found.SequenceEqual(_partners) && !_partner.GetPopup().Visible)
        {
            _partners.Clear();
            _partners.AddRange(found);
            _partner.Clear();
            _partner.AddItem("Its own crew");
            foreach (EntityId id in _partners)
            {
                _match!.LastView!.TryGetBuilding(id, out BuildingView each);
                _partner.AddItem($"With the {_match.Config.Buildings.GetDisplayName(each.Definition)}, {LineRow.Whereabouts(_building!, each)}");
            }
        }
    }

    private void ShowPartners()
    {
        int chosen = _building?.KnowHow is { Partner.IsNone: false } now ? _partners.IndexOf(now.Partner) + 1 : 0;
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

        PopupMenu menu = _shelf.GetPopup();
        MatchGoods goods = _match.Config.Goods;
        if (!_goods.SequenceEqual(goods.All))
        {
            _goods.Clear();
            _goods.AddRange(goods.All);
            menu.Clear();
            foreach (DefinitionId good in _goods)
            {
                menu.AddIconCheckItem(goods.GetIcon(good), goods.GetDisplayName(good));
                menu.SetItemIconMaxWidth(menu.ItemCount - 1, IconWidth);
            }
        }

        int chosen = 0;
        for (int i = 0; i < _goods.Count; i++)
        {
            bool isOn = _building!.StoreFor(StoreRole.Shelf)?.Limits[_goods[i]] > 0;
            chosen += isOn ? 1 : 0;
            menu.SetItemChecked(i, isOn);
        }

        _shelf.Text = chosen == 0 ? "Pick Goods for its shelf" : $"Goods on its shelf: {chosen} of {shelf.Goods}";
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
