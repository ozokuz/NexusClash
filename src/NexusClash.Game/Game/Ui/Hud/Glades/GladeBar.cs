using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;
using NexusClash.Data;

namespace NexusClash.Ui.Hud.Glades;

/// <summary>How far the crew of one Camp is, in the colour of its Side. Authored in glade_bar.tscn.</summary>
public sealed partial class GladeBar : VBoxContainer
{
    [Export] private Label _text = null!;
    [Export] private ProgressBar _bar = null!;

    public string Text => _text.Text;
    public double FilledPerMille => _bar.Value;

    public void Show(GladeCampView camp, SideId? reader, MatchConfig config)
    {
        UiKit.SetText(_text, GladeText.Of(camp, reader, config));
        _bar.Value = camp.FilledPerMille;
        _bar.SelfModulate = SidePaletteResource.Default.Of(camp.Side).Colour;
    }
}
