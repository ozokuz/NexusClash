using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Production;
using NexusClash.Ui.Kit;
using NexusClash.World;

namespace NexusClash.Ui.Hud.FactoryPanel;

/// <summary>
/// The "Conveyor" part of the selection panel for a player Production building ("FactoryControls"),
/// authored in factory_panel.tscn: progress ring, 5 queue slots, fixed two-line note area and a
/// queue button per Unit the factory makes pinned to the bottom. Its status chip and Pause [P] sit in the selection panel
/// header and are wired in selection_panel.tscn.
/// </summary>
public sealed partial class ProductionBuildingPanelView : VBoxContainer
{
    public const int SlotCount = 5;

    // Header chip + Pause [P], authored in the selection panel header
    [Export] private PanelContainer _chipRoot = null!;
    [Export] private Label _chipText = null!;
    [Export] private UiButton _pauseButton = null!;
    [Export] private TextureRect _pauseIcon = null!;

    // Conveyor
    [Export] private FactoryRingControl _ringControl = null!;
    [Export] private TextureRect _ringUnitIcon = null!;
    [Export] private Label _ringCenterText = null!;
    [Export] private PanelContainer _ringSecondsBadge = null!;
    [Export] private Label _ringSecondsText = null!;
    [Export] private FactoryQueueSlot[] _slots = [];
    [Export] private Label _noteText = null!;
    [Export] private Control _queueButtonGrid = null!;
    [Export] private PackedScene _queueButtonScene = null!;

    private readonly List<UnitQueueButton> _queueButtons = [];
    private UnitCatalog? _shownUnits;
    private IReadOnlyList<DefinitionId> _shownProduced = [];
    private ProductionBuilding? _factory;
    private SideState? _side;
    private MatchController? _match;
    private FactoryStatus _status;
    private string? _waitingReason;

    public bool IsShown => IsVisibleInTree();
    public bool IsChipShown => _chipRoot != null && _chipRoot.Visible;
    public string ChipText => _chipText != null ? _chipText.Text : string.Empty;
    public Color ChipTextColor => _chipText != null ? _chipText.GetThemeColor("font_color") : Colors.Transparent;
    public FactoryStatus Status => _status;
    public UiButton ProductionPauseButton => _pauseButton;
    public TextureRect ProductionPauseIcon => _pauseIcon;

    public float RingProgress => _ringControl != null ? _ringControl.Progress : 0f;
    public Color RingColor => _ringControl != null ? _ringControl.ProgressColor : Colors.Transparent;
    public Color RingTrackColor => _ringControl != null ? _ringControl.TrackColor : Colors.Transparent;
    public string RingCenterText => _ringCenterText != null && _ringCenterText.Visible ? _ringCenterText.Text : string.Empty;
    public string RingSecondsText => _ringSecondsBadge != null && _ringSecondsBadge.Visible ? _ringSecondsText.Text : string.Empty;
    public TextureRect RingUnitIcon => _ringUnitIcon;
    public Label NoteLabel => _noteText;
    public Color NoteColor => _noteText != null ? _noteText.GetThemeColor("font_color") : Colors.Transparent;
    public IReadOnlyList<UnitQueueButton> QueueButtons => _queueButtons;

    /// <summary>The button that queues Unit <paramref name="type"/>, which the shown factory must make.</summary>
    public UnitQueueButton QueueButton(DefinitionId type) =>
        _queueButtons.Find(button => button.Type == type) ?? throw new KeyNotFoundException($"No button queues {type}.");

    public UiButton Slot(int index) => _slots[index].Button;
    public bool IsSlotFull(int index) => _slots[index].IsFull;
    public TextureRect SlotIcon(int index) => _slots[index].Icon;
    public string SlotMoreText(int index) => _slots[index].MoreText.Visible ? _slots[index].MoreText.Text : string.Empty;

    public override void _Ready()
    {
        _pauseButton.Badge!.Key = ControlBindings.KeyLabel(ControlBindings.ToggleProductionPause);
        UiKit.AddTooltip(_pauseButton, PauseTooltip);
        UiKit.AddTooltip(_ringControl, () => RingTooltip()!);

        for (int i = 0; i < _slots.Length; i++)
        {
            int index = i;
            UiKit.AddTooltip(_slots[i].Button, () => SlotTooltip(index)!);
        }

        ShowUnits(UnitCatalog.Default, [.. UnitCatalog.Default.All.Select(unit => unit.DefinitionId)]);
    }

    /// <summary>Gives each Unit of <paramref name="units"/> the factory has <paramref name="produced"/> its queue button, in order.</summary>
    private void ShowUnits(UnitCatalog units, IReadOnlyList<DefinitionId> produced)
    {
        if (ReferenceEquals(_shownUnits, units) && _shownProduced.SequenceEqual(produced))
        {
            return;
        }

        _shownUnits = units;
        _shownProduced = produced;
        foreach (UnitQueueButton old in _queueButtons)
        {
            _queueButtonGrid.RemoveChild(old.Button);
            old.Button.QueueFree();
        }

        _queueButtons.Clear();
        foreach (DefinitionId id in produced)
        {
            if (!units.TryFind(id, out UnitDefinition? unit))
            {
                continue;
            }

            UiButton button = _queueButtonScene.Instantiate<UiButton>();
            button.Name = $"QueueBtn_{id}";
            _queueButtonGrid.AddChild(button);
            UnitQueueButton queue = button.GetNode<UnitQueueButton>("%QueueLogic");
            queue.Bind(unit, produced, () => QueueTooltip(id));
            queue.Picked += OnQueuePicked;
            _queueButtons.Add(queue);
        }
    }

    private void OnQueuePicked(string unitId) => OnQueueClicked(new DefinitionId(unitId));

    public void SetShown(bool shown)
    {
        UiKit.SetActive(this, shown);
        UiKit.SetActive(_chipRoot, shown);
        UiKit.SetActive(_pauseButton, shown);
        if (!shown)
        {
            _factory = null;
        }
    }

    public void Refresh(ProductionBuilding productionBuilding, SideState playerSide, MatchController? matchController)
    {
        _factory = productionBuilding;
        _side = playerSide;
        _match = matchController;
        MatchConfig? config = _match != null ? _match.Config : null;
        ShowUnits(config?.Units ?? UnitCatalog.Default, productionBuilding.ProducedIn(_match));
        GoodAmounts goods = StockpileAmounts() ?? default;
        _waitingReason = productionBuilding.GetWaitingReason(_side, goods, config);
        _status = productionBuilding.GetStatus(_side, goods, config);

        RefreshHeader();
        RefreshRing();
        RefreshSlots();

        string? note = _factory.IsPaused ? "Production paused." : _waitingReason;
        UiKit.SetText(_noteText, note);
        _noteText.ThemeTypeVariation = (_status == FactoryStatus.Waiting ? UiTextStyle.FactoryNoteAmber : UiTextStyle.FactoryNote).Variation;

        if (config != null)
        {
            GoodAmounts? available = StockpileAmounts();
            foreach (UnitQueueButton button in _queueButtons)
            {
                button.CostRow.SetCost(config.GetUnitBuildCost(button.Type), available, config.Goods);
            }
        }
    }

    private void RefreshHeader()
    {
        (string chipVariation, UiTextStyle chipStyle) = _status switch
        {
            FactoryStatus.Producing => (UiStyles.StatusChipProducing, UiTextStyle.StatusChipProducing),
            FactoryStatus.Waiting or FactoryStatus.Paused => (UiStyles.StatusChipWaiting, UiTextStyle.StatusChipWaiting),
            _ => (UiStyles.StatusChipIdle, UiTextStyle.StatusChipIdle)
        };

        UiKit.SetText(_chipText, _status.ToString().ToUpperInvariant());
        _chipText.ThemeTypeVariation = chipStyle.Variation;
        _chipRoot.ThemeTypeVariation = chipVariation;

        bool paused = _factory!.IsPaused;
        _pauseButton.Text = paused ? "Resume" : "Pause";
        _pauseButton.Label.ThemeTypeVariation = (paused ? UiTextStyle.ButtonCaptionAmber : UiTextStyle.ButtonCaption).Variation;
        _pauseButton.ThemeTypeVariation = paused ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
        _pauseIcon.Texture = UiIcons.Get(paused ? UiIcon.Play : UiIcon.Pause);
        _pauseIcon.Modulate = _pauseButton.Label.GetThemeColor("font_color");
    }

    private void RefreshRing()
    {
        bool building = _factory!.HasActiveBuild;
        bool amber = _status == FactoryStatus.Waiting || _status == FactoryStatus.Paused;
        _ringControl.IsWaiting = amber;
        _ringControl.Progress = building ? _factory.BuildProgress : (amber ? 1f : 0f);
        _ringControl.QueueRedraw();

        UiKit.SetActive(_ringUnitIcon, building);
        UiKit.SetActive(_ringCenterText, !building);
        UiKit.SetActive(_ringSecondsBadge, building);
        if (building)
        {
            _ringUnitIcon.Texture = UiIcons.Unit(_shownUnits!.Find(_factory.ActiveUnit));
            UiKit.SetText(_ringSecondsText, $"{_factory.RemainingSeconds:0.0}s");
        }
        else
        {
            UiKit.SetText(_ringCenterText, _status == FactoryStatus.Waiting ? "wait" : "idle");
        }
    }

    private void RefreshSlots()
    {
        IReadOnlyList<DefinitionId> waiting = _factory!.WaitingQueue;
        int count = waiting.Count;
        for (int i = 0; i < SlotCount; i++)
        {
            bool more = i == SlotCount - 1 && count > SlotCount;
            bool full = !more && i < count;
            DefinitionId type = full ? waiting[i] : _slots[i].Type;
            _slots[i].Show(full, more ? count - (SlotCount - 1) : 0, type, full ? UiIcons.Unit(_shownUnits!.Find(type)) : null);
        }
    }

    public TooltipContent QueueTooltip(DefinitionId type)
    {
        MatchConfig? config = _match != null ? _match.Config : null;
        UnitDefinition? unit = _shownUnits!.Find(type);
        Key hotkey = ControlBindings.QueueUnitKey(type, _shownProduced);
        TooltipContent content = new()
        {
            Title = $"Queue {_shownUnits!.GetDisplayName(type)}",
            Hotkey = hotkey != Key.None ? ControlBindings.KeyLabel(hotkey) : string.Empty,
            Body = unit?.Describe(config?.Pace) ?? string.Empty
        };

        if (config == null)
        {
            return content;
        }

        GoodAmounts cost = config.GetUnitBuildCost(type);
        content.Body = $"{content.Body}\n{unit?.BuildSeconds ?? 0f:0}s to build. Goods are taken when the build starts.";
        if (unit?.HalfPlaces < UnitRecord.WholePlace)
        {
            content.Body = $"{content.Body} {UnitPlaces.HalfNote}";
        }

        content.Cost = cost;
        content.Available = StockpileAmounts();
        content.Goods = config.Goods;
        content.CostEffect = _match?.DescribePurchase(cost);
        if (_side != null)
        {
            if (!_side.HasRoomFor(unit?.HalfPlaces ?? UnitRecord.WholePlace))
            {
                content.Warning = "Unit cap reached: it will wait in the queue";
            }
            else
            {
                string missing = config.Goods.FormatMissing(cost, StockpileAmounts() ?? default);
                if (!string.IsNullOrEmpty(missing))
                {
                    content.Warning = $"It will wait for {missing}";
                }
            }

            content.Warning = _match?.LockTextOf(_side.Side, type, place: _factory?.Building?.GlobalPosition.ToNumerics()) ?? content.Warning;
        }

        return content;
    }

    public TooltipContent? SlotTooltip(int index)
    {
        FactoryQueueSlot slot = _slots[index];
        if (slot.MoreCount > 0)
        {
            return new TooltipContent { Title = $"{slot.MoreCount} more queued" };
        }

        if (!slot.IsFull)
        {
            return null;
        }

        return new TooltipContent
        {
            Title = _shownUnits!.GetDisplayName(slot.Type),
            Body = $"#{index + 1} in queue. Click to remove it from the Production queue. Nothing has been spent on it yet, so there is no refund."
        };
    }

    public TooltipContent? RingTooltip()
    {
        if (_factory == null)
        {
            return null;
        }

        if (_factory.HasActiveBuild)
        {
            return new TooltipContent
            {
                Title = $"Building {_shownUnits!.GetDisplayName(_factory.ActiveUnit)}",
                Body = _factory.IsPaused
                    ? $"{_factory.RemainingSeconds:0.0}s left. Production paused."
                    : $"{_factory.RemainingSeconds:0.0}s left"
            };
        }

        if (_factory.IsPaused)
        {
            return new TooltipContent { Title = "Paused", Body = "Production paused. Press P to resume." };
        }

        if (!string.IsNullOrEmpty(_waitingReason))
        {
            return new TooltipContent { Title = "Waiting", Body = _waitingReason };
        }

        return new TooltipContent { Title = "Idle", Body = IdleHint() };
    }

    /// <summary>"Queue a unit with Z or X.", naming the keys of the Units this factory makes.</summary>
    private string IdleHint()
    {
        IEnumerable<string> keys = _shownProduced
            .Select(unit => ControlBindings.QueueUnitKey(unit, _shownProduced))
            .Where(key => key != Key.None)
            .Select(ControlBindings.KeyLabel);
        return $"Queue a unit with {string.Join(" or ", keys)}.";
    }

    private TooltipContent PauseTooltip()
    {
        bool paused = _factory != null && _factory.IsPaused;
        return new TooltipContent
        {
            Title = paused ? "Resume production" : "Pause production",
            Hotkey = ControlBindings.KeyLabel(ControlBindings.ToggleProductionPause),
            Body = paused ? "Start building from the queue again." : "Hold the queue. Nothing is refunded."
        };
    }

    private ProductionBuilding? ControllableFactory()
    {
        SideId? controlledSide = _match != null ? _match.ControlledSide : SideId.Cyan;
        Building? owner = _factory != null ? _factory.Building : null;
        return owner != null && owner.IsOperational && owner.Side == controlledSide ? _factory : null;
    }

    private void RefreshNow()
    {
        if (_factory != null && _side != null)
        {
            Refresh(_factory, _side, _match);
        }
    }

    /// <summary>Queues Unit <paramref name="type"/> on the shown factory, if the local player controls it.</summary>
    public void OnQueueClicked(DefinitionId type)
    {
        ProductionBuilding? target = ControllableFactory();
        if (target == null)
        {
            return;
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);

        target.EnqueueUnit(type, _match!);
        RefreshNow();
    }

    /// <summary>Connected to each FactoryQueueSlot's Clicked signal in factory_panel.tscn.</summary>
    public void OnSlotClicked(int index)
    {
        ProductionBuilding? target = ControllableFactory();
        if (target == null || !_slots[index].IsFull)
        {
            return;
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);

        target.RemoveWaitingEntry(index, _match!);
        RefreshNow();
    }

    /// <summary>Connected to the header's Pause [P] button in selection_panel.tscn.</summary>
    public void OnProductionPauseClicked()
    {
        ProductionBuilding? target = ControllableFactory();
        if (target == null)
        {
            return;
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);

        target.TogglePaused(_match!);
        RefreshNow();
    }

    private GoodAmounts? StockpileAmounts()
    {
        return _side != null ? _match?.LastView?.SideOf(_side.Side)?.Goods : null;
    }
}
