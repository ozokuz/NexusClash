using Godot;
using NexusClash.Simulation.Definitions;
using NexusClash.World.Environments;

namespace NexusClash.Ui.Screens.Title;

/// <summary>Match setup's picture of the picked Environment, with its rule in one sentence and what it is good and hard for. Authored in world_card.tscn; everything it says comes from the <see cref="EnvironmentDefinition"/>.</summary>
public sealed partial class WorldCard : HBoxContainer
{
    [Export] private TextureRect _picture = null!;
    [Export] private Label _rule = null!;
    [Export] private Label _goodFor = null!;
    [Export] private Label _hardFor = null!;

    /// <summary>What stands in for a world without a picture.</summary>
    [Export] private Texture2D? _noPicture;

    public TextureRect PictureRect => _picture;
    public Label RuleLabel => _rule;
    public Label GoodForLabel => _goodFor;
    public Label HardForLabel => _hardFor;

    /// <summary>Shows <paramref name="world"/> as it is in <paramref name="mode"/>.</summary>
    public void Show(EnvironmentDefinition world, DefinitionId mode)
    {
        _picture.Texture = world.Picture ?? _noPicture;
        Say(_rule, string.Empty, world.RuleIn(mode));
        Say(_goodFor, "Good for: ", world.GoodForIn(mode));
        Say(_hardFor, "Hard for: ", world.HardForIn(mode));
    }

    private static void Say(Label label, string before, string text)
    {
        label.Text = before + text;
        label.Visible = text.Length > 0;
    }
}
