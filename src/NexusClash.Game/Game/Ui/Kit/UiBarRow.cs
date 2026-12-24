using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>
/// A thin labelled bar authored in ui_bar_row.tscn: [18-unit lead (icon or short text) | 8-unit bar | value].
/// Used for HP, Cargo and Magazine in the selection panel. The fill colour is a Panel theme
/// variation, such as <see cref="UiStyles.BarFillGreen"/>, times an optional tint.
/// </summary>
public sealed partial class UiBarRow : HBoxContainer
{
    public const float LeadSize = 18f;
    public const float BarHeight = 8f;

    [Export] private TextureRect _icon = null!;
    [Export] private Label _leadText = null!;
    [Export] private Panel _fillPanel = null!;
    [Export] private Label _valueText = null!;

    private float _fraction;

    public TextureRect Icon => _icon;
    public Label LeadLabel => _leadText;
    public Label ValueLabel => _valueText;
    public string ValueText => _valueText.Text;
    public float Fraction => _fraction;
    public Color FillColor => _fillPanel.GetThemeStylebox("panel") is StyleBoxFlat box ? box.BgColor * _fillPanel.SelfModulate : Colors.Transparent;

    public void SetIcon(Texture2D? texture, Color tint)
    {
        _icon.Texture = texture;
        _icon.Modulate = tint;
        _icon.Visible = texture != null;
        _leadText.Visible = false;
    }

    public void SetLeadText(string text)
    {
        UiKit.SetText(_leadText, text);
        _leadText.Visible = true;
        _icon.Visible = false;
    }

    public void Set(float value, string text, string fillVariation, Color? tint = null)
    {
        _fraction = Mathf.Clamp(value, 0f, 1f);
        _fillPanel.AnchorRight = _fraction;
        _fillPanel.Visible = _fraction > 0f;
        _fillPanel.SelfModulate = tint ?? Colors.White;
        if (_fillPanel.ThemeTypeVariation != fillVariation)
        {
            _fillPanel.ThemeTypeVariation = fillVariation;
        }

        UiKit.SetText(_valueText, text);
    }
}
