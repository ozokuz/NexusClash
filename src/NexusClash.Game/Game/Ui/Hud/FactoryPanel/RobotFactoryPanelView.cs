using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings.RobotFactory;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Systems.Lan;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.FactoryPanel;

/// <summary>
/// The "Conveyor" part of the selection panel for a player Robot Factory ("FactoryControls"),
/// authored in factory_panel.tscn: progress ring, 5 queue slots, fixed two-line note area and two
/// queue buttons pinned to the bottom. Its status chip and Pause [P] sit in the selection panel
/// header and are wired in selection_panel.tscn.
/// </summary>
public sealed partial class RobotFactoryPanelView : VBoxContainer
{
    public const int SlotCount = 5;

    // Header chip + Pause [P], authored in the selection panel header
    [Export] private PanelContainer _chipRoot = null!;
    [Export] private Label _chipText = null!;
    [Export] private UiButton _pauseButton = null!;
    [Export] private TextureRect _pauseIcon = null!;

    // Conveyor
    [Export] private FactoryRingControl _ringControl = null!;
    [Export] private TextureRect _ringRobotIcon = null!;
    [Export] private Label _ringCenterText = null!;
    [Export] private PanelContainer _ringSecondsBadge = null!;
    [Export] private Label _ringSecondsText = null!;
    [Export] private FactoryQueueSlot[] _slots = [];
    [Export] private Label _noteText = null!;
    [Export] private UiButton _queueWorkerButton = null!;
    [Export] private UiButton _queueCombatButton = null!;
    [Export] private Label _queueWorkerName = null!;
    [Export] private Label _queueCombatName = null!;
    [Export] private TextureRect _queueWorkerIcon = null!;
    [Export] private TextureRect _queueCombatIcon = null!;
    [Export] private UiCostRow _queueWorkerCost = null!;
    [Export] private UiCostRow _queueCombatCost = null!;

    private RobotFactory? _factory;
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
    public TextureRect RingRobotIcon => _ringRobotIcon;
    public Label NoteLabel => _noteText;
    public Color NoteColor => _noteText != null ? _noteText.GetThemeColor("font_color") : Colors.Transparent;
    public UiButton QueueWorkerButton => _queueWorkerButton;
    public UiButton QueueCombatButton => _queueCombatButton;
    public UiCostRow QueueCostRow(RobotType type) => type == RobotType.CombatRobot ? _queueCombatCost : _queueWorkerCost;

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

        BindQueueButton(_queueWorkerButton, _queueWorkerName, _queueWorkerIcon, RobotType.Worker, ControlBindings.QueueWorker);
        BindQueueButton(_queueCombatButton, _queueCombatName, _queueCombatIcon, RobotType.CombatRobot, ControlBindings.QueueCombatRobot);
    }

    private void BindQueueButton(UiButton button, Label name, TextureRect icon, RobotType type, Key hotkey)
    {
        button.Badge!.Key = ControlBindings.KeyLabel(hotkey);
        (type == RobotType.CombatRobot ? _queueCombatCost : _queueWorkerCost).SetCost(default);
        name.Text = BuildingCatalog.GetRobotDisplayName(type);
        icon.Texture = UiIcons.Robot(type);
        UiKit.AddTooltip(button, () => QueueTooltip(type));
    }

    /// <summary>Connected to the Queue Worker button in factory_panel.tscn.</summary>
    public void OnQueueWorkerPressed() => OnQueueClicked(RobotType.Worker);

    /// <summary>Connected to the Queue Combat robot button in factory_panel.tscn.</summary>
    public void OnQueueCombatPressed() => OnQueueClicked(RobotType.CombatRobot);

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

    public void Refresh(RobotFactory robotFactory, SideState playerSide, MatchController? matchController)
    {
        _factory = robotFactory;
        _side = playerSide;
        _match = matchController;
        MatchConfig? config = _match != null ? _match.Config : null;
        GoodAmounts goods = StockpileAmounts() ?? default;
        _waitingReason = robotFactory.GetWaitingReason(_side, goods, config);
        _status = robotFactory.GetStatus(_side, goods, config);

        RefreshHeader();
        RefreshRing();
        RefreshSlots();

        string? note = _factory.IsPaused ? "Production paused." : _waitingReason;
        UiKit.SetText(_noteText, note);
        _noteText.ThemeTypeVariation = (_status == FactoryStatus.Waiting ? UiTextStyle.FactoryNoteAmber : UiTextStyle.FactoryNote).Variation;

        if (config != null)
        {
            GoodAmounts? available = StockpileAmounts();
            _queueWorkerCost.SetCost(config.GetRobotBuildCost(RobotType.Worker), available);
            _queueCombatCost.SetCost(config.GetRobotBuildCost(RobotType.CombatRobot), available);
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

        UiKit.SetActive(_ringRobotIcon, building);
        UiKit.SetActive(_ringCenterText, !building);
        UiKit.SetActive(_ringSecondsBadge, building);
        if (building)
        {
            _ringRobotIcon.Texture = UiIcons.Robot(_factory.ActiveRobotType);
            UiKit.SetText(_ringSecondsText, $"{_factory.RemainingSeconds:0.0}s");
        }
        else
        {
            UiKit.SetText(_ringCenterText, _status == FactoryStatus.Waiting ? "wait" : "idle");
        }
    }

    private void RefreshSlots()
    {
        IReadOnlyList<RobotType> waiting = _factory!.WaitingQueue;
        int count = waiting.Count;
        for (int i = 0; i < SlotCount; i++)
        {
            bool more = i == SlotCount - 1 && count > SlotCount;
            bool full = !more && i < count;
            _slots[i].Show(full, more ? count - (SlotCount - 1) : 0, full ? waiting[i] : _slots[i].Type);
        }
    }

    public TooltipContent QueueTooltip(RobotType type)
    {
        MatchConfig? config = _match != null ? _match.Config : null;
        Key hotkey = type == RobotType.CombatRobot ? ControlBindings.QueueCombatRobot : ControlBindings.QueueWorker;
        TooltipContent content = new()
        {
            Title = $"Queue {BuildingCatalog.GetRobotDisplayName(type)}",
            Hotkey = ControlBindings.KeyLabel(hotkey),
            Body = BuildingCatalog.GetRobotDescription(type)
        };

        if (config == null)
        {
            return content;
        }

        GoodAmounts cost = config.GetRobotBuildCost(type);
        content.Body = $"{content.Body}\n{config.GetRobotBuildSeconds(type):0}s to build. Goods are taken when the build starts.";
        content.Cost = cost;
        content.Available = StockpileAmounts();
        if (_side != null)
        {
            if (_side.UsedRobotCap >= config.MaxRobotsPerSide)
            {
                content.Warning = "Robot cap reached: it will wait in the queue";
            }
            else
            {
                string missing = GoodCatalog.FormatMissing(cost, StockpileAmounts() ?? default);
                if (!string.IsNullOrEmpty(missing))
                {
                    content.Warning = $"It will wait for {missing}";
                }
            }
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
            Title = BuildingCatalog.GetRobotDisplayName(slot.Type),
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
                Title = $"Building {BuildingCatalog.GetRobotDisplayName(_factory.ActiveRobotType)}",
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

        return new TooltipContent { Title = "Idle", Body = "Queue a robot with Z or X." };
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

    private RobotFactory? ControllableFactory()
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

    private void OnQueueClicked(RobotType type)
    {
        RobotFactory? target = ControllableFactory();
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
        if (lan != null && lan.IsLanGuest)
        {
            _match?.LanSync?.SendRobotFactoryEnqueueToHost(target.Building, type);
            return;
        }

        target.EnqueueRobot(type, _match!);
        RefreshNow();
    }

    /// <summary>Connected to each FactoryQueueSlot's Clicked signal in factory_panel.tscn.</summary>
    public void OnSlotClicked(int index)
    {
        RobotFactory? target = ControllableFactory();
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
        if (lan != null && lan.IsLanGuest)
        {
            _match?.LanSync?.SendRobotFactoryCancelWaitingToHost(target.Building, index);
            return;
        }

        target.RemoveWaitingEntry(index, _match!);
        RefreshNow();
    }

    /// <summary>Connected to the header's Pause [P] button in selection_panel.tscn.</summary>
    public void OnProductionPauseClicked()
    {
        RobotFactory? target = ControllableFactory();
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
        if (lan != null && lan.IsLanGuest)
        {
            _match?.LanSync?.SendToggleFactoryPauseToHost(target.Building);
            return;
        }

        target.TogglePaused(_match!);
        RefreshNow();
    }

    private GoodAmounts? StockpileAmounts()
    {
        return _side != null && _match != null ? _match.GoodsOf(_side.Side) : null;
    }
}
