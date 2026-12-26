using System.Collections.Generic;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Roads;

/// <summary>What each Side paid for the roads it has planned (<see cref="RoadPayment"/>).</summary>
public sealed partial class RoadNetwork
{
    /// <summary>By Seat, in the order they were paid.</summary>
    private readonly List<RoadPayment>[] _payments;

    /// <summary>Notes what <paramref name="side"/> paid for <paramref name="cells"/> cells and returns its number for their plans; 0 for no cells.</summary>
    internal int NotePayment(SideId side, RoadKind kind, int price, int cells, List<DepotCharge> charges)
    {
        if (cells <= 0)
        {
            return 0;
        }

        List<RoadPayment> payments = _payments[(int)side];
        int id = payments.Count == 0 ? 1 : payments[^1].Id + 1;
        payments.Add(new RoadPayment(id, kind, price, cells, charges));
        return id;
    }

    /// <summary>The payment with that number; null when there is none.</summary>
    internal RoadPayment? PaymentOf(SideId side, int id) => id == 0 ? null : _payments[(int)side].Find(payment => payment.Id == id);

    /// <summary>What <paramref name="side"/> planned on <paramref name="cell"/> is laid: it is planned and can be paid back no more.</summary>
    internal void FinishPlan(SideId side, int cell, RoadPlan plan)
    {
        RemovePlan(side, cell);
        PaymentOf(side, plan.Payment)?.NoteLaid();
        PaymentOf(side, plan.CrossingPayment)?.NoteLaid();
        ForgetSpentPayments(side);
    }

    internal void ForgetSpentPayments(SideId side) => _payments[(int)side].RemoveAll(payment => payment.IsSpent);

    private void WalkPayments(IStateWalker walker)
    {
        foreach (List<RoadPayment> payments in _payments)
        {
            Match.WalkList(walker, payments, payment =>
            {
                RoadPayment walked = payment ?? new RoadPayment(0, default, 0, 0, []);
                walked.Walk(walker);
                return walked;
            });
        }
    }
}
