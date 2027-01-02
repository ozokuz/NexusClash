using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>
/// What the patience all Sides share (<see cref="PatienceRecord"/>) is worth to a Bot in business: what it would lose while one of its buildings is closed, over the points there are until then. It gives food that costs less than that,
/// and digs on only where a piece brings more.
/// </summary>
internal static class PatienceDirector
{
    /// <summary>Above how much patience nobody minds it yet.</summary>
    private const int MindsBelow = 40;

    public static void Tick(IDesk desk)
    {
        if (desk.View.Patience is not { Left: < MindsBelow } || desk.PatienceRules is not PatienceRecord rules)
        {
            return;
        }

        foreach (PatienceCare care in rules.Cares)
        {
            int good = desk.IndexOf(care.Good);
            if (good >= 0 && desk.SpareOf(good) >= care.Amount && desk.SaleOf(good, care.Amount) < desk.PatiencePoint * care.Points)
            {
                desk.Does(MatchOrder.GivePatience(desk.Seat, care.Good));
                return;
            }
        }
    }

    /// <summary>What one point is worth while there is <paramref name="left"/>, when all work earns <paramref name="earnings"/> a minute in <paramref name="buildings"/> buildings.</summary>
    public static double WorthOfPoint(PatienceRecord? rules, int? left, double earnings, int buildings) =>
        rules == null || left is not (< MindsBelow and int now) || buildings == 0 ? 0d : SimMath.Max(0d, earnings) / buildings * rules.ClosedSeconds / 60d / SimMath.Max(1, now);

    /// <summary>What taking a piece of <paramref name="good"/> costs then.</summary>
    public static double TollOf(PatienceRecord? rules, DefinitionId good, double point)
    {
        foreach (PatienceTaking take in rules?.Takes ?? [])
        {
            if (take.Good == good)
            {
                return point * take.PerHundred / 100d;
            }
        }

        return 0d;
    }
}
