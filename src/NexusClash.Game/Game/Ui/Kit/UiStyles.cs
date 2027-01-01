using Godot;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Ui.Kit;

/// <summary>
/// Names of the theme type variations in Game/Ui/Kit/theme.tres that code picks between,
/// for example a primary button or the amber state of a label. The look lives in the theme.
/// </summary>
public static class UiStyles
{
    // Buttons
    public const string Button = "UiButton";
    public const string PrimaryButton = "PrimaryButton";
    public const string DangerButton = "DangerButton";
    public const string AccentButton = "AccentButton";
    public const string HudButton = "HudButton";
    /// <summary>With icons of Goods and Units on it, whose colours need a dark plate.</summary>
    public const string UnitButton = "UnitButton";
    public const string ButtonCaptionLabel = "ButtonCaptionLabel";
    public const string PanelButton = "PanelButton";
    /// <summary>The button of a panel of the HUD that is open.</summary>
    public const string PanelOpenButton = "PanelOpenButton";
    /// <summary>The button of a closed panel that a hint speaks of.</summary>
    public const string PanelHintButton = "PanelHintButton";
    public const string HudSmallButton = "HudSmallButton";
    public const string HudSmallAmberButton = "HudSmallAmberButton";
    /// <summary>Says that something is wrong; a click leads there.</summary>
    public const string HudAlarmButton = "HudAlarmButton";
    public const string HudSmallPausedButton = "HudSmallPausedButton";
    public const string SettingsRowLabel = "SettingsRowLabel";
    public const string BodyMutedLabel = "BodyMutedLabel";
    public const string SmallMutedLabel = "SmallMutedLabel";
    public const string SmallBoldAmberLabel = "SmallBoldAmberLabel";
    /// <summary>A card of the build bar; Short while the Side can't pay for it, Off while it may not build it, On while it is being placed.</summary>
    public const string BuildBarCard = "BuildBarCard";
    public const string BuildBarCardOn = "BuildBarCardOn";
    public const string BuildCardButton = "BuildCardButton";
    public const string BuildCardActiveButton = "BuildCardActiveButton";
    public const string QueueSlotButton = "QueueSlotButton";
    public const string QueueSlotFullButton = "QueueSlotFullButton";
    public const string GroupTileButton = "GroupTileButton";
    public const string SegmentButton = "SegmentButton";
    public const string SegmentSelectedButton = "SegmentSelectedButton";
    /// <summary>The selected tab where they are stacked, as in the build bar.</summary>
    public const string BuildTabSelectedButton = "BuildTabSelectedButton";
    /// <summary>What is chosen or switched on beside others, where that isn't a page.</summary>
    public const string ChoiceSelectedButton = "ChoiceSelectedButton";
    public const string ToggleButton = "ToggleButton";
    public const string ToggleOnButton = "ToggleOnButton";
    public const string MarketRowButton = "MarketRowButton";
    public const string MarketRowSelectedButton = "MarketRowSelectedButton";
    public const string SettingsDropdown = "SettingsDropdown";
    public const string SettingsDropdownPopup = "SettingsDropdownPopup";

    // Panel containers
    public const string HudPanel = "HudPanel";
    public const string CardPanel = "CardPanel";
    public const string OpaqueCardPanel = "OpaqueCardPanel";
    public const string TooltipPanel = "TooltipPanel";
    public const string NoticePanel = "NoticePanel";
    /// <summary>A line of what goes on; Loud shortly before the player's time to answer is over.</summary>
    public const string NoticeRow = "NoticeRow";
    public const string NoticeRowLoud = "NoticeRowLoud";
    public const string ErrorPanel = "ErrorPanel";
    public const string PillPanel = "PillPanel";
    public const string BuildBarPanel = "BuildBarPanel";
    public const string SelectionPanel = "SelectionPanel";
    public const string AlertPanel = "AlertPanel";
    public const string BannerPanel = "BannerPanel";
    public const string AddressPanel = "AddressPanel";
    public const string StatusChipIdle = "StatusChipIdle";
    public const string StatusChipProducing = "StatusChipProducing";
    public const string StatusChipWaiting = "StatusChipWaiting";
    public const string RingSecondsBadge = "RingSecondsBadge";
    public const string SegmentTrack = "SegmentTrack";
    /// <summary>A row of a list to pick from; Hover while the mouse is over it, Marked while the keyboard is on it.</summary>
    public const string ListRow = "ListRow";
    public const string ListRowHover = "ListRowHover";
    public const string ListRowMarked = "ListRowMarked";
    public const string ListRowNameLabel = "ListRowNameLabel";
    public const string ListRowNoteLabel = "ListRowNoteLabel";
    public const string ListRowTextLabel = "ListRowTextLabel";
    public const string ListRowCurrentLabel = "ListRowCurrentLabel";
    /// <summary>The row of the Settings screen that the keyboard is on.</summary>
    public const string SettingsRowMarked = "SettingsRowMarked";
    public const string StockpileEntry = "StockpileEntry";
    public const string StockpileEntryHover = "StockpileEntryHover";

    // Plain panels
    public const string Backdrop = "Backdrop";
    public const string TitleBackdrop = "TitleBackdrop";
    public const string Divider = "Divider";
    public const string BarFillGreen = "BarFillGreen";
    /// <summary>A white fill, tinted in the Good's own bar colour.</summary>
    public const string BarFillGood = "BarFillGood";
    public const string BarFillMagazine = "BarFillMagazine";
    public const string BarFillProgress = "BarFillProgress";
    public const string BarFillPaused = "BarFillPaused";
    public const string BuildCardRing = "BuildCardRing";
    public const string SlotRemoveOverlay = "SlotRemoveOverlay";
    public const string ToggleKnob = "ToggleKnob";
    public const string ToggleKnobOn = "ToggleKnobOn";
    public const string ToggleKnobDisabled = "ToggleKnobDisabled";
    public const string SelectionBox = "SelectionBox";

    // Other controls
    public const string LineEdit = "UiLineEdit";
    public const string ReleaseNotes = "ReleaseNotes";

    /// <summary>The pin in the header of a panel, or of a part of it that can be pinned on its own.</summary>
    public static string PinButton(bool isPinned) => isPinned ? "PanelHeaderButtonOn" : "PanelHeaderButton";

    /// <summary>The cost-row amount label for a font size of 10, 12 or 14 and a state.</summary>
    public static string CostAmount(int fontSize, UiCostAmountState state) => state switch
    {
        UiCostAmountState.Muted => $"CostAmount{fontSize}MutedLabel",
        UiCostAmountState.Short => $"CostAmount{fontSize}ShortLabel",
        _ => $"CostAmount{fontSize}Label"
    };
}
