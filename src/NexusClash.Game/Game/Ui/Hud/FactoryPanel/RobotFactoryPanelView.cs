using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Data;
using NexusClash.Entities.Buildings.RobotFactory;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Player;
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
    [Export] private PanelContainer chipRoot = null!;
    [Export] private Label chipText = null!;
    [Export] private UiButton pauseButton = null!;
    [Export] private TextureRect pauseIcon = null!;

    // Conveyor
    [Export] private FactoryRingControl ringControl = null!;
    [Export] private TextureRect ringRobotIcon = null!;
    [Export] private Label ringCenterText = null!;
    [Export] private PanelContainer ringSecondsBadge = null!;
    [Export] private Label ringSecondsText = null!;
    [Export] private FactoryQueueSlot[] slots = [];
    [Export] private Label noteText = null!;
    [Export] private UiButton queueWorkerButton = null!;
    [Export] private UiButton queueCombatButton = null!;
    [Export] private Label queueWorkerName = null!;
    [Export] private Label queueCombatName = null!;
    [Export] private TextureRect queueWorkerIcon = null!;
    [Export] private TextureRect queueCombatIcon = null!;
    [Export] private UiCostRow queueWorkerCost = null!;
    [Export] private UiCostRow queueCombatCost = null!;

    private RobotFactory? factory;
    private SideState? side;
    private MatchController? match;
    private FactoryStatus status;
    private string? waitingReason;

    public bool IsShown => IsVisibleInTree();
    public bool IsChipShown => chipRoot != null && chipRoot.Visible;
    public string ChipText => chipText != null ? chipText.Text : string.Empty;
    public Color ChipTextColor => chipText != null ? chipText.GetThemeColor("font_color") : Colors.Transparent;
    public FactoryStatus Status => status;
    public UiButton ProductionPauseButton => pauseButton;
    public TextureRect ProductionPauseIcon => pauseIcon;

    public float RingProgress => ringControl != null ? ringControl.Progress : 0f;
    public Color RingColor => ringControl != null ? ringControl.ProgressColor : Colors.Transparent;
    public Color RingTrackColor => ringControl != null ? ringControl.TrackColor : Colors.Transparent;
    public string RingCenterText => ringCenterText != null && ringCenterText.Visible ? ringCenterText.Text : string.Empty;
    public string RingSecondsText => ringSecondsBadge != null && ringSecondsBadge.Visible ? ringSecondsText.Text : string.Empty;
    public TextureRect RingRobotIcon => ringRobotIcon;
    public Label NoteLabel => noteText;
    public Color NoteColor => noteText != null ? noteText.GetThemeColor("font_color") : Colors.Transparent;
    public UiButton QueueWorkerButton => queueWorkerButton;
    public UiButton QueueCombatButton => queueCombatButton;
    public UiCostRow QueueCostRow(RobotType type) => type == RobotType.CombatRobot ? queueCombatCost : queueWorkerCost;

    public UiButton Slot(int index) => slots[index].Button;
    public bool IsSlotFull(int index) => slots[index].IsFull;
    public TextureRect SlotIcon(int index) => slots[index].Icon;
    public string SlotMoreText(int index) => slots[index].MoreText.Visible ? slots[index].MoreText.Text : string.Empty;

    public override void _Ready()
    {
        pauseButton.Badge!.Key = ControlBindings.KeyLabel(ControlBindings.ToggleProductionPause);
        UiKit.AddTooltip(pauseButton, PauseTooltip);
        UiKit.AddTooltip(ringControl, () => RingTooltip()!);

        for (int i = 0; i < slots.Length; i++)
        {
            int index = i;
            UiKit.AddTooltip(slots[i].Button, () => SlotTooltip(index)!);
        }

        BindQueueButton(queueWorkerButton, queueWorkerName, queueWorkerIcon, RobotType.Worker, ControlBindings.QueueWorker);
        BindQueueButton(queueCombatButton, queueCombatName, queueCombatIcon, RobotType.CombatRobot, ControlBindings.QueueCombatRobot);
    }

    private void BindQueueButton(UiButton button, Label name, TextureRect icon, RobotType type, Key hotkey)
    {
        button.Badge!.Key = ControlBindings.KeyLabel(hotkey);
        (type == RobotType.CombatRobot ? queueCombatCost : queueWorkerCost).SetCost(default);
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
        UiKit.SetActive(chipRoot, shown);
        UiKit.SetActive(pauseButton, shown);
        if (!shown)
        {
            factory = null;
        }
    }

    public void Refresh(RobotFactory robotFactory, SideState playerSide, MatchController? matchController)
    {
        factory = robotFactory;
        side = playerSide;
        match = matchController;
        MatchConfig? config = match != null ? match.Config : null;
        waitingReason = robotFactory.GetWaitingReason(side, config);
        status = robotFactory.GetStatus(side, config);

        RefreshHeader();
        RefreshRing();
        RefreshSlots();

        string? note = factory.IsPaused ? "Production paused." : waitingReason;
        UiKit.SetText(noteText, note);
        noteText.ThemeTypeVariation = (status == FactoryStatus.Waiting ? UiTextStyle.FactoryNoteAmber : UiTextStyle.FactoryNote).Variation;

        if (config != null)
        {
            GoodAmounts? available = StockpileAmounts();
            queueWorkerCost.SetCost(config.GetRobotBuildCost(RobotType.Worker), available);
            queueCombatCost.SetCost(config.GetRobotBuildCost(RobotType.CombatRobot), available);
        }
    }

    private void RefreshHeader()
    {
        (string chipVariation, UiTextStyle chipStyle) = status switch
        {
            FactoryStatus.Producing => (UiStyles.StatusChipProducing, UiTextStyle.StatusChipProducing),
            FactoryStatus.Waiting or FactoryStatus.Paused => (UiStyles.StatusChipWaiting, UiTextStyle.StatusChipWaiting),
            _ => (UiStyles.StatusChipIdle, UiTextStyle.StatusChipIdle)
        };

        UiKit.SetText(chipText, status.ToString().ToUpperInvariant());
        chipText.ThemeTypeVariation = chipStyle.Variation;
        chipRoot.ThemeTypeVariation = chipVariation;

        bool paused = factory!.IsPaused;
        pauseButton.Text = paused ? "Resume" : "Pause";
        pauseButton.Label.ThemeTypeVariation = (paused ? UiTextStyle.ButtonCaptionAmber : UiTextStyle.ButtonCaption).Variation;
        pauseButton.ThemeTypeVariation = paused ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
        pauseIcon.Texture = UiIcons.Get(paused ? UiIcon.Play : UiIcon.Pause);
        pauseIcon.Modulate = pauseButton.Label.GetThemeColor("font_color");
    }

    private void RefreshRing()
    {
        bool building = factory!.HasActiveBuild;
        bool amber = status == FactoryStatus.Waiting || status == FactoryStatus.Paused;
        ringControl.IsWaiting = amber;
        ringControl.Progress = building ? factory.BuildProgress : (amber ? 1f : 0f);
        ringControl.QueueRedraw();

        UiKit.SetActive(ringRobotIcon, building);
        UiKit.SetActive(ringCenterText, !building);
        UiKit.SetActive(ringSecondsBadge, building);
        if (building)
        {
            ringRobotIcon.Texture = UiIcons.Robot(factory.ActiveRobotType);
            UiKit.SetText(ringSecondsText, $"{factory.RemainingSeconds:0.0}s");
        }
        else
        {
            UiKit.SetText(ringCenterText, status == FactoryStatus.Waiting ? "wait" : "idle");
        }
    }

    private void RefreshSlots()
    {
        IReadOnlyList<RobotType> waiting = factory!.WaitingQueue;
        int count = waiting.Count;
        for (int i = 0; i < SlotCount; i++)
        {
            bool more = i == SlotCount - 1 && count > SlotCount;
            bool full = !more && i < count;
            slots[i].Show(full, more ? count - (SlotCount - 1) : 0, full ? waiting[i] : slots[i].Type);
        }
    }

    public TooltipContent QueueTooltip(RobotType type)
    {
        MatchConfig? config = match != null ? match.Config : null;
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
        if (side != null)
        {
            if (side.UsedRobotCap >= config.MaxRobotsPerSide)
            {
                content.Warning = "Robot cap reached: it will wait in the queue";
            }
            else
            {
                string missing = GoodCatalog.FormatMissing(cost, side.Stockpile.Amounts);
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
        FactoryQueueSlot slot = slots[index];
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
        if (factory == null)
        {
            return null;
        }

        if (factory.HasActiveBuild)
        {
            return new TooltipContent
            {
                Title = $"Building {BuildingCatalog.GetRobotDisplayName(factory.ActiveRobotType)}",
                Body = factory.IsPaused
                    ? $"{factory.RemainingSeconds:0.0}s left. Production paused."
                    : $"{factory.RemainingSeconds:0.0}s left"
            };
        }

        if (factory.IsPaused)
        {
            return new TooltipContent { Title = "Paused", Body = "Production paused. Press P to resume." };
        }

        if (!string.IsNullOrEmpty(waitingReason))
        {
            return new TooltipContent { Title = "Waiting", Body = waitingReason };
        }

        return new TooltipContent { Title = "Idle", Body = "Queue a robot with Z or X." };
    }

    private TooltipContent PauseTooltip()
    {
        bool paused = factory != null && factory.IsPaused;
        return new TooltipContent
        {
            Title = paused ? "Resume production" : "Pause production",
            Hotkey = ControlBindings.KeyLabel(ControlBindings.ToggleProductionPause),
            Body = paused ? "Start building from the queue again." : "Hold the queue. Nothing is refunded."
        };
    }

    private RobotFactory? ControllableFactory()
    {
        SideId? controlledSide = match != null ? match.ControlledSide : SideId.Cyan;
        Building? owner = factory != null ? factory.Building : null;
        return owner != null && owner.IsOperational && owner.Side == controlledSide ? factory : null;
    }

    private void RefreshNow()
    {
        if (factory != null && side != null)
        {
            Refresh(factory, side, match);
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
            match?.LanSync?.SendRobotFactoryEnqueueToHost(target.Building, type);
            return;
        }

        target.EnqueueRobot(type, match!);
        RefreshNow();
    }

    /// <summary>Connected to each FactoryQueueSlot's Clicked signal in factory_panel.tscn.</summary>
    public void OnSlotClicked(int index)
    {
        RobotFactory? target = ControllableFactory();
        if (target == null || !slots[index].IsFull)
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
            match?.LanSync?.SendRobotFactoryCancelWaitingToHost(target.Building, index);
            return;
        }

        target.RemoveWaitingEntry(index, match!);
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
            match?.LanSync?.SendToggleFactoryPauseToHost(target.Building);
            return;
        }

        target.TogglePaused(match!);
        RefreshNow();
    }

    private GoodAmounts? StockpileAmounts()
    {
        return side != null && side.Stockpile != null ? side.Stockpile.Amounts : null;
    }
}
