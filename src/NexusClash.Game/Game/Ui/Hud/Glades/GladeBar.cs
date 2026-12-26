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

    public void Show(GladeCampView camp, SideId? reader, MatchConfig config, string? way = null)
    {
        UiKit.SetText(_text, GladeText.Of(camp, reader, config, way));
        Fill(camp.FilledPerMille, camp.Side);
    }

    /// <summary>The same for the fighters of a Side.</summary>
    public void Show(GladeForceView force, SideId? reader)
    {
        UiKit.SetText(_text, GladeText.Of(force, reader));
        Fill(force.FilledPerMille, force.Side);
    }

    /// <summary>How near to waking what lies in the Glade is. That is nobody's, so it has the colour of a warning.</summary>
    public void ShowUnrest(int perMille)
    {
        UiKit.SetText(_text, $"Sleeps, {perMille / 10} % awake");
        _bar.Value = perMille;
        _bar.SelfModulate = new Color(1f, 0.75f, 0.3f);
    }

    private void Fill(int perMille, SideId side)
    {
        _bar.Value = perMille;
        _bar.SelfModulate = SidePaletteResource.Default.Of(side).Colour;
    }
}
