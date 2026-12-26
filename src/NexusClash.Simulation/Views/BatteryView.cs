using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Views;

/// <summary>A Unit's battery as its Team sees it. That one is flat everybody sees, by <see cref="UnitConditionFlags.Flat"/>.</summary>
/// <param name="PerMille">What is left in thousandths; 0 only for a flat one.</param>
/// <param name="SecondsLeft">For how many more seconds of work it lasts. A load makes it less.</param>
/// <param name="AutoCharge">Whether it goes to charge by itself.</param>
/// <param name="GoesOn">True while it was told to go on until its job is done.</param>
/// <param name="Trouble">Why it won't be charged in time; none while all is well.</param>
public sealed record BatteryView(int PerMille, int SecondsLeft, bool AutoCharge, bool GoesOn, ChargePhase Phase, ChargeTrouble Trouble)
{
    public bool IsFlat => PerMille == 0;
}

/// <summary>Who charges at a building.</summary>
/// <param name="Pads">How many can at once.</param>
/// <param name="Charging">How many do.</param>
/// <param name="Coming">How many wait there or are on their way.</param>
/// <param name="SharePercent">How fast it charges now, in percent: less while it gets too little power.</param>
public sealed record ChargingView(int Pads, int Charging, int Coming, int SharePercent);
