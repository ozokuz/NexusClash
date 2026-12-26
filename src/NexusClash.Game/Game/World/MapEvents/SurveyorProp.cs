using System.Linq;
using Godot;
using NexusClash.MapEvents;
using NexusClash.Match;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Views;

namespace NexusClash.World.MapEvents;

/// <summary>One of the Surveyor's stakes, from when she plants it on.</summary>
public sealed partial class SurveyorProp : MapEventProp
{
    [Export] private Node3D _stake = null!;
    [Export] private Node3D _tripod = null!;

    private EventStakeView? _shown;

    public override string Note => _shown is not EventStakeView stake ? string.Empty
        : $"{(stake.Claims == 1 ? "1 Claim" : $"{stake.Claims} Claims")}{(stake.Holders.Count > 0 ? $" for {string.Join(", ", stake.Holders.Select(side => SideNames.Of(side)))}" : string.Empty)}";

    public override void Show(MapEventView mapEvent, MatchController match)
    {
        if (mapEvent.Contest is PlantStakesView view && Number < view.Stakes.Count)
        {
            _shown = view.Stakes[Number];
            _stake.Visible = _shown.IsPlanted;
            _tripod.Visible = _shown.IsPlanted && (Number + 1 == view.Stakes.Count || !view.Stakes[Number + 1].IsPlanted);
        }
    }

    public override EventWork? WorkAt(Vector3 point) => _shown is { IsPlanted: false } ? new AttendWork(Number, $"wait here for stake {Number + 1}") : null;
}
