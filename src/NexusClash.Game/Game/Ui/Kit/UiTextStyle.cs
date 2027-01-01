using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>
/// How a kit Label reads: a Label type variation in theme.tres (font, size and colour)
/// plus the alignment and wrapping that belong to its layout.
/// </summary>
public readonly struct UiTextStyle
{
    public readonly string Variation;
    public readonly HorizontalAlignment Alignment;
    public readonly bool Wrap;

    public UiTextStyle(string variation, HorizontalAlignment alignment = HorizontalAlignment.Left, bool wrap = true)
    {
        Variation = variation;
        Alignment = alignment;
        Wrap = wrap;
    }

    public static readonly UiTextStyle Body = new("BodyLabel");
    public static readonly UiTextStyle BodyMuted = new("BodyMutedLabel");
    public static readonly UiTextStyle BodyError = new("BodyErrorLabel");
    public static readonly UiTextStyle HeadingAccent = new("HeadingAccentLabel");
    public static readonly UiTextStyle Heading2 = new("Heading2Label");
    public static readonly UiTextStyle Heading2Accent = new("Heading2AccentLabel");
    public static readonly UiTextStyle Heading2Amber = new("Heading2AmberLabel");
    public static readonly UiTextStyle Heading2Player = new("Heading2PlayerLabel");
    public static readonly UiTextStyle Heading2Enemy = new("Heading2EnemyLabel");
    public static readonly UiTextStyle Title = new("TitleLabel");
    public static readonly UiTextStyle Lead = new("LeadLabel");
    public static readonly UiTextStyle LeadMuted = new("LeadMutedLabel");
    public static readonly UiTextStyle LeadError = new("LeadErrorLabel");
    public static readonly UiTextStyle SmallMuted = new("SmallMutedLabel");
    public static readonly UiTextStyle SmallDim = new("SmallDimLabel");
    public static readonly UiTextStyle SmallBold = new("SmallBoldLabel");
    /// <summary>On a plate in the accent colour.</summary>
    public static readonly UiTextStyle SmallBoldOnAccent = new("SmallBoldOnAccentLabel");
    /// <summary>On a plain button.</summary>
    public static readonly UiTextStyle SmallBoldOnButton = new("SmallBoldOnButtonLabel");
    /// <summary>On a selected row of a table.</summary>
    public static readonly UiTextStyle SmallBoldOnRow = new("SmallBoldOnRowLabel");
    public static readonly UiTextStyle SmallBoldAmber = new("SmallBoldAmberLabel");
    public static readonly UiTextStyle SmallBoldGood = new("SmallBoldGoodLabel");
    public static readonly UiTextStyle SmallBoldBad = new("SmallBoldBadLabel");
    public static readonly UiTextStyle CaptionMuted = new("CaptionMutedLabel");
    public static readonly UiTextStyle SectionCaption = new("SectionCaptionLabel");
    public static readonly UiTextStyle Button = new("ButtonLabel", HorizontalAlignment.Center);
    public static readonly UiTextStyle ButtonSmall = new("ButtonLabelSmall", HorizontalAlignment.Center);
    public static readonly UiTextStyle ButtonSmallMuted = new("ButtonLabelSmallMuted", HorizontalAlignment.Center);
    public static readonly UiTextStyle ButtonLarge = new("ButtonLabelLarge", HorizontalAlignment.Center);
    public static readonly UiTextStyle ButtonGlyph = new("ButtonGlyphLabel", HorizontalAlignment.Center);
    public static readonly UiTextStyle ButtonCaption = new("ButtonCaptionLabel");
    public static readonly UiTextStyle ButtonCaptionAmber = new("ButtonCaptionAmberLabel");
    public static readonly UiTextStyle Badge = new("BadgeLabel", HorizontalAlignment.Center, false);
    public static readonly UiTextStyle BadgeLarge = new("BadgeLabelLarge", HorizontalAlignment.Center, false);
    public static readonly UiTextStyle TooltipTitle = new("TooltipTitleLabel");
    public static readonly UiTextStyle TooltipWarning = new("TooltipWarningLabel");
    public static readonly UiTextStyle PageTitle = new("PageTitleLabel");
    public static readonly UiTextStyle PageBody = new("PageBodyLabel");
    public static readonly UiTextStyle SettingsRow = new("SettingsRowLabel");
    public static readonly UiTextStyle SettingsValue = new("SettingsValueLabel", HorizontalAlignment.Right, false);
    public static readonly UiTextStyle CardName = new("CardNameLabel", HorizontalAlignment.Center);
    public static readonly UiTextStyle CardNameMuted = new("CardNameMutedLabel", HorizontalAlignment.Center);
    public static readonly UiTextStyle Alert = new("AlertLabel", HorizontalAlignment.Center, false);
    public static readonly UiTextStyle Banner = new("BannerLabel", HorizontalAlignment.Center, false);
    public static readonly UiTextStyle Address = new("AddressLabel", HorizontalAlignment.Center, false);
    public static readonly UiTextStyle ErrorMessage = new("ErrorMessageLabel");
    public static readonly UiTextStyle StatusChipIdle = new("StatusChipIdleLabel", HorizontalAlignment.Center, false);
    public static readonly UiTextStyle StatusChipProducing = new("StatusChipProducingLabel", HorizontalAlignment.Center, false);
    public static readonly UiTextStyle StatusChipWaiting = new("StatusChipWaitingLabel", HorizontalAlignment.Center, false);
    public static readonly UiTextStyle RingCenter = new("RingCenterLabel", HorizontalAlignment.Center, false);
    public static readonly UiTextStyle RingSeconds = new("RingSecondsLabel", HorizontalAlignment.Center, false);
    public static readonly UiTextStyle FactoryNote = new("FactoryNoteLabel");
    public static readonly UiTextStyle FactoryNoteAmber = new("FactoryNoteAmberLabel");
    public static readonly UiTextStyle SlotMore = new("SlotMoreLabel", HorizontalAlignment.Center, false);
    public static readonly UiTextStyle SlotRemove = new("SlotRemoveLabel", HorizontalAlignment.Center, false);
    public static readonly UiTextStyle QueueName = new("QueueNameLabel", HorizontalAlignment.Left, false);
    public static readonly UiTextStyle GroupCount = new("GroupCountLabel", HorizontalAlignment.Left, false);
    public static readonly UiTextStyle StockpileAmount = new("StockpileAmountLabel", HorizontalAlignment.Left, false);
    public static readonly UiTextStyle StockpileAmountAmber = new("StockpileAmountAmberLabel", HorizontalAlignment.Left, false);
    public static readonly UiTextStyle StockpileCap = new("StockpileCapLabel", HorizontalAlignment.Left, false);

    public UiTextStyle WithAlignment(HorizontalAlignment alignment) => new(Variation, alignment, Wrap);
    public UiTextStyle NoWrap() => new(Variation, Alignment, false);
}
