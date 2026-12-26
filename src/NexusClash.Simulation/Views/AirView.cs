using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Views;

/// <summary>The air a Unit carries as its Team sees it.</summary>
/// <param name="PerMille">What is left in its tank in thousandths; 0 only for an empty one.</param>
/// <param name="SecondsLeft">For how many more seconds in the open it lasts.</param>
/// <param name="GoesOn">True while it was told to go on until its job is done.</param>
/// <param name="Trouble">Why it won't get back in time; none while all is well.</param>
public sealed record AirView(int PerMille, int SecondsLeft, bool GoesOn, AirPhase Phase, AirTrouble Trouble)
{
    public bool IsEmpty => PerMille == 0;
}
