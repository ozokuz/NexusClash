using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Production;

namespace NexusClash.Simulation.Views;

/// <summary>What a building takes to bring its next Unit sooner: whether it pays by itself, and whether it did in this countdown.</summary>
/// <param name="TimeCut">The share of the time left that goes when it pays.</param>
/// <param name="LeastTimeLeft">It doesn't pay once less than this share of the countdown is left.</param>
public sealed record PaidArrivalView(GoodAmount Cost, float TimeCut, float LeastTimeLeft, bool IsOn, bool IsPaid)
{
    internal static PaidArrivalView? Of(ArrivalRecord arrivals, ArrivalState state) =>
        arrivals.Price is ArrivalPriceRecord price ? new PaidArrivalView(price.Cost, price.TimeCut, price.LeastTimeLeft, state.PaysByItself, state.IsPaid) : null;
}
