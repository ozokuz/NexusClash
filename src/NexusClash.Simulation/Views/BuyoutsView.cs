using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;

namespace NexusClash.Simulation.Views;

/// <summary>How far the buying out has come, the same for every viewer.</summary>
/// <param name="FinalCalls">The Final Calls that are running, in the order they started.</param>
/// <param name="Done">Who was bought out by whom and when, in order.</param>
/// <param name="ClosingBellTick">The tick after which the Closing Bell ends the match.</param>
/// <param name="HeldPricePerMille">What a Share that somebody holds costs now, as a share of the plain price, in thousandths: less late in the match.</param>
public sealed record BuyoutsView(ValueList<FinalCall> FinalCalls, ValueList<Buyout> Done, long ClosingBellTick, int HeldPricePerMille)
{
    /// <summary>The Final Call on <paramref name="side"/>; null when nobody is buying it.</summary>
    public FinalCall? FinalCallOn(SideId side)
    {
        foreach (FinalCall call in FinalCalls)
        {
            if (call.Side == side)
            {
                return call;
            }
        }

        return null;
    }
}
