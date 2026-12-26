using Godot;
using NexusClash.Player;
using NexusClash.Simulation.Reasons;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Ui.Hud.Reasons;

/// <summary>Where on the Map a step of a chain is, and the camera's jump to it.</summary>
public static class ReasonPlaces
{
    /// <summary>The place of <paramref name="step"/>; null for one that is nowhere or that <paramref name="view"/> no longer has.</summary>
    public static Vector3? Of(ReasonStep step, MatchView view) =>
        step.Place is System.Numerics.Vector3 place ? place.ToGodot()
            : view.TryGetBuilding(step.At, out BuildingView building) ? building.Position.ToGodot()
            : view.TryGetDeposit(step.At, out DepositView deposit) ? deposit.Position.ToGodot()
            : null;

    /// <summary>Moves the camera that <paramref name="control"/> is drawn over to <paramref name="place"/>.</summary>
    public static void JumpTo(Node control, Vector3 place) => (control.GetViewport().GetCamera3D() as RtsCameraController)?.CenterOn(place);
}
