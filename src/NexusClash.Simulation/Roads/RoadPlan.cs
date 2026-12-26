using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Roads;

/// <summary>One cell of road a Side means to lay or tear up, until its Workers have done it.</summary>
/// <param name="Becomes">What will lie there: nothing for a road to be torn up.</param>
/// <param name="Payment">The number of the <see cref="RoadPayment"/> for it, which may have cost nothing; 0 when the road itself isn't laid by it.</param>
/// <param name="CrossingPayment">The number of the payment for the crossing on it; 0 without one.</param>
/// <param name="WorkDone">How long Workers have worked on it, in seconds.</param>
public readonly record struct RoadPlan(RoadCell Becomes, int Payment, int CrossingPayment, float WorkDone)
{
    public bool IsTearUp => Becomes.Kind == RoadKind.None;

    internal static RoadPlan Walk(IStateWalker walker, RoadPlan plan)
    {
        int code = plan.Becomes.Code;
        int payment = plan.Payment;
        int crossingPayment = plan.CrossingPayment;
        float workDone = plan.WorkDone;
        walker.Walk(ref code);
        walker.Walk(ref payment);
        walker.Walk(ref crossingPayment);
        walker.Walk(ref workDone);
        return new RoadPlan(new RoadCell((byte)code), payment, crossingPayment, workDone);
    }
}

/// <summary>A Worker's Order to lay and tear up roads: it does one cell after the other. It ends with the Order.</summary>
/// <param name="Unit">The Worker.</param>
/// <param name="Cell">The cell it works on or walks to.</param>
internal readonly record struct RoadJob(EntityId Unit, int Cell)
{
    internal static RoadJob Walk(IStateWalker walker, RoadJob job)
    {
        int unit = job.Unit.Value;
        int cell = job.Cell;
        walker.Walk(ref unit);
        walker.Walk(ref cell);
        return new RoadJob(new EntityId(unit), cell);
    }
}
