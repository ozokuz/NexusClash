using Godot;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Deals;

/// <summary>A contract nobody signed yet as the closed contract board shows it, authored in contract_brief.tscn: the Good, how many of it and what they pay.</summary>
public sealed partial class ContractBrief : HBoxContainer
{
    [Export] private TextureRect _icon = null!;
    [Export] private Label _text = null!;

    public string BriefText => _text.Text;

    public void ShowContract(Texture2D? icon, string text)
    {
        _icon.Texture = icon;
        UiKit.SetText(_text, text);
    }
}
