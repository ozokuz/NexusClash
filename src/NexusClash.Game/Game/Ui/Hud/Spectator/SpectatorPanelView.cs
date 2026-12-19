using System.Collections.Generic;
using Godot;
using NexusClash.Match;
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
    [Export] private UiPanel panel = null!;
    [Export] private OptionButton fogSwitcher = null!;
    [Export] private VBoxContainer sideRowsRoot = null!;
    [Export] private PackedScene sideRowScene = null!;

    private readonly List<SpectatorSideRow> sideRows = new();
    private readonly List<FogView> fogChoices = new();
    private FogOfWarSystem? fog;

    public UiPanel Panel => panel;
    public bool IsShown => panel.IsVisibleInTree();
    public IReadOnlyList<SpectatorSideRow> SideRows => sideRows;
    public OptionButton FogSwitcher => fogSwitcher;

    public IReadOnlyList<string> FogChoiceNames
    {
        get
        {
            List<string> names = new();
            for (int i = 0; i < fogChoices.Count; i++)
            {
                names.Add(fogChoices[i].Name);
            }

            return names;
        }
    }

    /// <summary>Shows the panel for <paramref name="match"/>'s Sides while it is spectated; hides it otherwise.</summary>
    public void Bind(MatchController match)
    {
        Unbind();
        panel.Visible = match.IsSpectating;
        if (!match.IsSpectating)
        {
            return;
        }

        foreach (SideId side in match.SideIds)
        {
            SpectatorSideRow row = sideRowScene.Instantiate<SpectatorSideRow>();
            sideRowsRoot.AddChild(row);
            row.Bind(match.GetSide(side), match.MaxRobotsPerSide);
            sideRows.Add(row);
        }

        fog = match.FogOfWar;
        if (fog == null)
        {
            return;
        }

        fogSwitcher.Clear();
        foreach (FogView view in fog.SpectatorViewChoices)
        {
            fogChoices.Add(view);
            fogSwitcher.AddItem(view.Name);
        }

        fog.SpectatorViewChanged += ShowSelectedView;
        if (fog.SpectatorView != null)
        {
            ShowSelectedView(fog.SpectatorView);
        }
    }

    public override void _ExitTree() => Unbind();

    /// <summary>Connected to the fog switcher's item_selected in spectator_panel.tscn.</summary>
    public void SelectFogChoice(long index)
    {
        if (fog != null && index >= 0 && index < fogChoices.Count)
        {
            fog.ShowSpectatorView(fogChoices[(int)index]);
        }
    }

    /// <summary>Updates every Side's row now.</summary>
    public void RefreshNow()
    {
        foreach (SpectatorSideRow row in sideRows)
        {
            row.Stockpile.Refresh();
            row.Refresh();
        }
    }

    private void ShowSelectedView(FogView view)
    {
        int index = fogChoices.IndexOf(view);
        if (index >= 0 && fogSwitcher.Selected != index)
        {
            fogSwitcher.Select(index);
        }
    }

    private void Unbind()
    {
        if (fog != null)
        {
            fog.SpectatorViewChanged -= ShowSelectedView;
        }

        fog = null;

        foreach (SpectatorSideRow row in sideRows)
        {
            row.GetParent()?.RemoveChild(row);
            row.QueueFree();
        }

        sideRows.Clear();
        fogChoices.Clear();
    }
}
