namespace NexusClash.Simulation.Movement;

/// <summary>How hard Robots steer around each other; the numbers come from the match rules.</summary>
/// <param name="NeighbourDistance">Robots farther apart than this, in metres, ignore each other.</param>
/// <param name="TimeHorizon">How many seconds ahead a Robot looks for a collision to sidestep.</param>
/// <param name="SideStepWeight">How hard a Robot sidesteps a predicted collision, in Robot speeds.</param>
/// <param name="SeparationWeight">How much of an overlap two Robots undo in one tick.</param>
public readonly record struct AvoidanceTuning(
    float NeighbourDistance,
    float TimeHorizon,
    float SideStepWeight,
    float SeparationWeight);
