using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Reasons;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Reasons;

/// <summary>
/// Why the selected building stands still, authored in reason_bar.tscn: the chain of reasons, each with a button that shows its place, and at its end one
/// or two buttons that give the Orders that would help. They do no more than the player could.
/// </summary>
public sealed partial class ReasonBar : VBoxContainer
{
    [Export] private Container _rowsRoot = null!;
    [Export] private PackedScene _rowScene = null!;
    [Export] private Control _helpsRoot = null!;
    [Export] private UiButton[] _helpButtons = [];

    private readonly List<ReasonRow> _rows = [];
    private ValueList<MatchOrder> _helps = [];
    private MatchController? _match;

    public bool IsShown => Visible;

    /// <summary>The steps it shows, the first reason first.</summary>
    public IReadOnlyList<ReasonRow> Rows => [.. _rows.Where(row => row.Visible)];

    public IReadOnlyList<UiButton> HelpButtons => [.. _helpButtons.Where(button => button.Visible)];

    /// <summary>Shows why <paramref name="building"/> stands still, with the Orders that help when the player <paramref name="controls"/> it; hides while it works.</summary>
    public void Refresh(BuildingView building, MatchController? match, bool controls)
    {
        if (building.IsRemembered || building.Detail?.Standstill is not Standstill why || match?.LastView is not MatchView view)
        {
            Clear();
            return;
        }

        (_match, _helps) = (match, controls ? why.Helps : []);
        while (_rows.Count < why.Steps.Count)
        {
            ReasonRow row = _rowScene.Instantiate<ReasonRow>();
            _rowsRoot.AddChild(row);
            row.PlacePicked += Show;
            _rows.Add(row);
        }

        for (int i = 0; i < _rows.Count; i++)
        {
            if (i < why.Steps.Count)
            {
                ReasonStep step = why.Steps[i];
                _rows[i].Set(ReasonText.Of(step, view, match.Config), step.At == building.Id ? null : ReasonPlaces.Of(step, view), isCause: i == why.Steps.Count - 1);
            }
            else
            {
                UiKit.SetActive(_rows[i], false);
            }
        }

        for (int i = 0; i < _helpButtons.Length; i++)
        {
            UiKit.SetActive(_helpButtons[i], i < _helps.Count);
            _helpButtons[i].Text = i < _helps.Count ? ReasonText.OfHelp(_helps[i]) : string.Empty;
        }

        UiKit.SetActive(_helpsRoot, _helps.Count > 0);
        UiKit.SetActive(this, true);
    }

    /// <summary>Hides the bar and forgets the building.</summary>
    public void Clear()
    {
        (_match, _helps) = (null, []);
        UiKit.SetActive(this, false);
    }

    /// <summary>Connected to the buttons at the end, bound to their number.</summary>
    public void OnHelpPressed(int index)
    {
        if (index < _helps.Count)
        {
            HudOrders.Give(this, _match, _helps[index]);
        }
    }

    private void Show(Vector3 place)
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        ReasonPlaces.JumpTo(this, place);
    }
}
