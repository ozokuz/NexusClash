using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Systems.FogOfWar;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Spectator;

/// <summary>
/// The Spectator's panel at top centre, authored in spectator_panel.tscn: a fog switcher (full
/// reveal or any Side's view) and one <see cref="SpectatorSideRow"/> per Side. The rows are
/// instanced from <c>sideRowScene</c> because the number of Sides comes from the match. Hidden
/// unless the local player spectates.
/// </summary>
public sealed partial class SpectatorPanelView : Node
{
    [Export] private UiPanel _panel = null!;
    [Export] private OptionButton _fogSwitcher = null!;
    [Export] private VBoxContainer _sideRowsRoot = null!;
    [Export] private PackedScene _sideRowScene = null!;

    private readonly List<SpectatorSideRow> _sideRows = new();
    private readonly List<FogView> _fogChoices = new();
    private FogOfWarSystem? _fog;

    public UiPanel Panel => _panel;
    public bool IsShown => _panel.IsVisibleInTree();
    public IReadOnlyList<SpectatorSideRow> SideRows => _sideRows;
    public OptionButton FogSwitcher => _fogSwitcher;

    public IReadOnlyList<string> FogChoiceNames
    {
        get
        {
            List<string> names = new();
            for (int i = 0; i < _fogChoices.Count; i++)
            {
                names.Add(_fogChoices[i].Name);
            }

            return names;
        }
    }

    /// <summary>Shows the panel for <paramref name="match"/>'s Sides while it is spectated; hides it otherwise.</summary>
    public void Bind(MatchController match)
    {
        Unbind();
        _panel.Visible = match.IsSpectating;
        if (!match.IsSpectating)
        {
            return;
        }

        foreach (SideId side in match.SideIds)
        {
            SpectatorSideRow row = _sideRowScene.Instantiate<SpectatorSideRow>();
            _sideRowsRoot.AddChild(row);
            row.Bind(match.GetSide(side), match.MaxRobotsPerSide, match);
            _sideRows.Add(row);
        }

        _fog = match.FogOfWar;
        if (_fog == null)
        {
            return;
        }

        _fogSwitcher.Clear();
        foreach (FogView view in _fog.SpectatorViewChoices)
        {
            _fogChoices.Add(view);
            _fogSwitcher.AddItem(view.Name);
        }

        _fog.SpectatorViewChanged += ShowSelectedView;
        if (_fog.SpectatorView != null)
        {
            ShowSelectedView(_fog.SpectatorView);
        }
    }

    public override void _ExitTree() => Unbind();

    /// <summary>Connected to the fog switcher's item_selected in spectator_panel.tscn.</summary>
    public void SelectFogChoice(long index)
    {
        if (_fog != null && index >= 0 && index < _fogChoices.Count)
        {
            _fog.ShowSpectatorView(_fogChoices[(int)index]);
        }
    }

    /// <summary>Updates every Side's row now.</summary>
    public void RefreshNow()
    {
        foreach (SpectatorSideRow row in _sideRows)
        {
            row.Stockpile.Refresh();
            row.Refresh();
        }
    }

    private void ShowSelectedView(FogView view)
    {
        int index = _fogChoices.IndexOf(view);
        if (index >= 0 && _fogSwitcher.Selected != index)
        {
            _fogSwitcher.Select(index);
        }
    }

    private void Unbind()
    {
        if (_fog != null)
        {
            _fog.SpectatorViewChanged -= ShowSelectedView;
        }

        _fog = null;

        foreach (SpectatorSideRow row in _sideRows)
        {
            row.GetParent()?.RemoveChild(row);
            row.QueueFree();
        }

        _sideRows.Clear();
        _fogChoices.Clear();
    }
}
