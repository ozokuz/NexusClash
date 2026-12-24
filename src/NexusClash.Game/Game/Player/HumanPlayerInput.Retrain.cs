using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Lan;
using NexusClash.Systems.Orders;

namespace NexusClash.Player;

/// <summary>
/// Retrain from the local player: they pick a job for the selected Units in the selection panel, then
/// right-click a building that offers it. Where a building offers the selection only one job, a
/// right-click alone is enough.
/// </summary>
public sealed partial class HumanPlayerInput
{
    private const string PickAJobRefusal = "Pick a job to Retrain for first";

    /// <summary>The job picked for the next right-click on a building; null when none is.</summary>
    public DefinitionId? PickedRetrainJob { get; private set; }

    /// <summary>Raised when <see cref="PickedRetrainJob"/> changes.</summary>
    public event Action? RetrainJobChanged;

    /// <summary>Picks <paramref name="job"/> for the selected Units, or puts it back when it is already picked.</summary>
    public void ToggleRetrainJob(DefinitionId job)
    {
        if (!IsSpectating)
        {
            SetRetrainJob(PickedRetrainJob == job ? null : job);
        }
    }

    public QueueOrderResult IssueRetrainOrderForLocalPlayer(IReadOnlyList<Unit> units, Building building, DefinitionId job, bool queued = false)
    {
        if (units == null || units.Count == 0)
        {
            return new QueueOrderResult(0, 0, "No Units selected");
        }

        if (IsSpectating)
        {
            return new QueueOrderResult(0, units.Count, SpectatingRefusal);
        }

        var lan = LanSession.From(this);
        if (lan != null && lan.IsLanMatch && !lan.IsGameplayReady)
        {
            return new QueueOrderResult(0, units.Count, "Match not ready");
        }

        return UnitCommandService.IssueRetrainOrder(units, building, job, queued, ActiveMatch);
    }

    private void SetRetrainJob(DefinitionId? job)
    {
        if (PickedRetrainJob != job)
        {
            PickedRetrainJob = job;
            RetrainJobChanged?.Invoke();
        }
    }

    /// <summary>Forgets the picked job once no selected Unit can take it.</summary>
    private void KeepRetrainJobForSelection()
    {
        if (PickedRetrainJob is DefinitionId job
            && !(ActiveMatch is { LastView: MatchView view, Definitions: MatchDefinitions definitions }
                && RetrainJobs.OfferedTo(SelectedViews(view), LocalSide, view, definitions).Exists(change => change.To == job)))
        {
            SetRetrainJob(null);
        }
    }

    /// <summary>
    /// Takes a right-click on the own finished <paramref name="building"/> as a Retrain Order when it
    /// offers the picked job, or, with none picked, offers the selection a job; false when the click means something else.
    /// </summary>
    private bool TryRightClickRetrain(Building building, bool queued, Vector2? cursorPos)
    {
        if (ActiveMatch is not { LastView: MatchView view, Definitions: MatchDefinitions definitions })
        {
            return false;
        }

        BuildingRecord record = definitions.GetBuilding(building.Type);
        if (record.Retrains.Count == 0)
        {
            return false;
        }

        List<RetrainRecord> offered = RetrainJobs.OfferedAt(record, SelectedViews(view));
        if (PickedRetrainJob == null)
        {
            if (offered.Count == 0)
            {
                return false;
            }

            if (offered.Count > 1)
            {
                OrderRefusedAtCursor?.Invoke(PickAJobRefusal, cursorPos ?? GetViewport()?.GetMousePosition() ?? Vector2.Zero);
                return true;
            }
        }

        DefinitionId job = PickedRetrainJob ?? offered[0].To;

        // The rest of a mixed selection keeps to what it does; with nobody fit, the match says why.
        List<Unit> able = [.. _selection.SelectedUnits.Where(unit => unit.Shown is UnitView shown
            && record.Retrains.Any(change => change.To == job && RetrainJobs.CanTake(shown, change)))];
        PingOrder(MatchOrderKind.Retrain, building, building.GlobalPosition);
        IssueRetrainOrderForLocalPlayer(able.Count > 0 ? able : [.. _selection.SelectedUnits], building, job, queued);
        SetRetrainJob(null);
        return true;
    }

    private List<UnitView> SelectedViews(MatchView view)
    {
        List<UnitView> selected = [];
        foreach (Simulation.Matches.EntityId id in _selection.SelectedUnitIds)
        {
            if (view.TryGetUnit(id, out UnitView unit) && unit.Side == LocalSide)
            {
                selected.Add(unit);
            }
        }

        return selected;
    }
}
