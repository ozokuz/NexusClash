using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>
/// A thin labelled bar authored in ui_bar_row.tscn: [18-unit lead (icon or short text) | 8-unit bar | value].
/// Used for HP, Cargo and Magazine in the selection panel. The fill colour is a Panel theme
/// variation (<see cref="UiStyles.BarFill"/>).
/// </summary>
public sealed partial class UiBarRow : HBoxContainer
{
    public const float LeadSize = 18f;
    public const float BarHeight = 8f;

    [Export] private TextureRect icon = null!;
    [Export] private Label leadText = null!;
    [Export] private Panel fillPanel = null!;
    [Export] private Label valueText = null!;

    private float fraction;

    public TextureRect Icon => icon;
    public Label LeadLabel => leadText;
    public Label ValueLabel => valueText;
    public string ValueText => valueText.Text;
    public float Fraction => fraction;
    public Color FillColor => fillPanel.GetThemeStylebox("panel") is StyleBoxFlat box ? box.BgColor : Colors.Transparent;

    public void SetIcon(Texture2D? texture, Color tint)
    {
        icon.Texture = texture;
        icon.Modulate = tint;
        icon.Visible = texture != null;
        leadText.Visible = false;
    }

    public void SetLeadText(string text)
    {
        UiKit.SetText(leadText, text);
        leadText.Visible = true;
        icon.Visible = false;
    }

    public void Set(float value, string text, string fillVariation)
    {
        fraction = Mathf.Clamp(value, 0f, 1f);
        fillPanel.AnchorRight = fraction;
        fillPanel.Visible = fraction > 0f;
        if (fillPanel.ThemeTypeVariation != fillVariation)
        {
            fillPanel.ThemeTypeVariation = fillVariation;
        }

        UiKit.SetText(valueText, text);
    }
}
