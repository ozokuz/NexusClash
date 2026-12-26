using Godot;
using NexusClash.Research;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Research;

/// <summary>
/// One technology in the tree, authored in technology_card.tscn: its picture and name, a strip in the colour of its state, and at the right what it takes, how far it is or its place in
/// the queue. A thin bar along its top is how far its Side is with the Breakthrough. A click picks it.
/// </summary>
public sealed partial class TechnologyCard : Button
{
    private const float MarkGap = 4f;

    [Export] private TextureRect _icon = null!;
    [Export] private Label _name = null!;
    [Export] private Label _mark = null!;
    [Export] private Panel _strip = null!;
    [Export] private Control _progress = null!;
    [Export] private Control _progressFill = null!;
    [Export] private Control _deed = null!;
    [Export] private Control _deedFill = null!;
    [Export] private Control _needed = null!;

    /// <summary>Its number in the tree.</summary>
    public int Number { get; set; }

    /// <summary>Where it stands: its column among all cards of a row, and its row, two for each branch.</summary>
    public Vector2I Spot { get; set; }

    public string NameText => _name.Text;
    public string MarkText => _mark.Text;

    /// <summary>How far its Side is with the Breakthrough, from 0 to 1.</summary>
    public float DeedShare => _deed.Visible ? _deedFill.AnchorRight : 0f;

    /// <summary>True for one that the picked technology needs.</summary>
    public bool IsNeeded => _needed.Visible;

    public bool IsCut => _name.GetLineCount() > _name.GetVisibleLineCount();

    /// <summary>Shows the technology with what its Side has of it; without a <paramref name="status"/> it is a rival's, of which only the name is known.</summary>
    public void ShowTechnology(TechnologyDefinition? technology, string name, TechnologyStatus? status, bool isPicked, bool isNeeded)
    {
        _icon.Texture = technology?.Icon;
        UiKit.SetText(_name, name);
        TechnologyState state = status?.State ?? TechnologyState.Open;
        bool isLocked = state is TechnologyState.NeedsTier or TechnologyState.NeedsOther or TechnologyState.Closed;
        _name.ThemeTypeVariation = (isLocked ? UiTextStyle.CardNameMuted : UiTextStyle.CardName).Variation;
        _icon.Modulate = state == TechnologyState.Closed ? new Color(1f, 1f, 1f, 0.15f) : isLocked ? new Color(1f, 1f, 1f, 0.45f) : Colors.White;
        UiKit.SetText(_mark, status is TechnologyStatus shown ? MarkOf(shown) : string.Empty);
        _mark.ThemeTypeVariation = (state == TechnologyState.Known || status is { IsBroken: true, Place: 0, State: not (TechnologyState.Studied or TechnologyState.Closed) } ? UiTextStyle.SmallBoldGood
            : state == TechnologyState.Studied || status is { Place: > 0 } ? UiTextStyle.SmallBoldAmber
            : UiTextStyle.SmallMuted).Variation;
        _name.OffsetRight = _mark.OffsetRight - _mark.GetMinimumSize().X - MarkGap;
        UiKit.SetActive(_strip, !isLocked);
        _strip.ThemeTypeVariation = state switch
        {
            TechnologyState.Known => UiStyles.BarFillGreen,
            TechnologyState.Studied => UiStyles.BarFillProgress,
            _ => UiStyles.BarFillPaused,
        };
        float share = status is { Price: > 0, State: not TechnologyState.Known } part ? Mathf.Clamp(part.Knowledge / part.Price, 0f, 1f) : 0f;
        UiKit.SetActive(_progress, share > 0f);
        _progressFill.AnchorRight = share;
        UiKit.SetActive(_deed, status is { Goal: > 0, Note.Progress: > 0 });
        _deedFill.AnchorRight = status is { Goal: > 0 } towards ? (float)towards.Note.Progress / towards.Goal : 0f;
        UiKit.SetActive(_needed, isNeeded);
        ThemeTypeVariation = isPicked ? UiStyles.BuildCardActiveButton : UiStyles.BuildCardButton;
    }

    private static string MarkOf(TechnologyStatus status) => status switch
    {
        { State: TechnologyState.Known } => "✓",
        { State: TechnologyState.Closed } => "✕",
        { State: TechnologyState.Studied } => $"{ResearchText.Amount(status.Knowledge)}/{status.Price}",
        { Place: > 0 } => $"#{status.Place}",
        _ => status.Price.ToString(),
    };
}
