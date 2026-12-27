using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Stories;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Events;

/// <summary>What buying and selling, land and hired Workers ask of the match, in a mode with Credits or without (Match.Company.cs).</summary>
internal partial interface IEventHost
{
    /// <summary>Why <paramref name="side"/> can't pay <paramref name="price"/> now; none when it can.</summary>
    OrderRejection MayPay(SideId side, Payment price);

    /// <summary>Takes <paramref name="price"/> from <paramref name="side"/>, which has it.</summary>
    void Take(SideId side, Payment price);

    void Give(SideId side, Payment payment);

    /// <summary>Whose purse <paramref name="side"/> pays out of: its owner's when it was bought.</summary>
    SideId PurseOf(SideId side);

    /// <summary>The middle of the free, level ground of <paramref name="cells"/> by <paramref name="cells"/> that is nearest to the HQ of <paramref name="side"/>; null without any that begins within <paramref name="reach"/> cells of it.</summary>
    Vector3? FindPlot(SideId side, int cells, int reach);

    /// <summary>True while nothing stands on such ground at <paramref name="center"/> and nobody staked it.</summary>
    bool IsPlotFree(Vector3 center, int cells);

    /// <summary>A neutral <paramref name="building"/> stands at <paramref name="at"/> from now on.</summary>
    EntityId Erect(DefinitionId building, Vector3 at);

    /// <summary>True while <paramref name="building"/> is neither destroyed nor taken down.</summary>
    bool IsStanding(EntityId building);

    /// <summary>A finished <paramref name="building"/> of <paramref name="side"/> stands at <paramref name="at"/> from now on. The land comes with it.</summary>
    void SettleAt(SideId side, DefinitionId building, Vector3 at);

    /// <summary>Takes a neutral <paramref name="building"/> down without a trace; nothing for none.</summary>
    void TakeDown(EntityId building);

    /// <summary>Calls up to <paramref name="count"/> Workers of <paramref name="side"/> away from what they do, idle ones and those near <paramref name="at"/> first. <paramref name="kept"/> are left to it.</summary>
    IReadOnlyList<CompanyHand> Hire(SideId side, Vector3 at, int count, int kept);

    /// <summary>Has <paramref name="worker"/> walk to <paramref name="building"/>, where it goes in and is no Unit of the match any more. One that is late (<paramref name="isLate"/>) is let in all the same.</summary>
    /// <returns>True once it is inside.</returns>
    bool GoInto(EntityId worker, EntityId building, bool isLate);

    /// <summary>A <paramref name="worker"/> of <paramref name="side"/> comes out of <paramref name="building"/>, or stands at its HQ when that is gone.</summary>
    void BringBack(SideId side, DefinitionId worker, EntityId building);

    /// <summary>
    /// Recipe number <paramref name="turn"/> of <paramref name="works"/> runs once: with a Market from its Shelf and back onto it, and elsewhere out of the stores of <paramref name="side"/> and into them. Nothing happens
    /// where something is missing.
    /// </summary>
    void WorkFor(SideId side, DefinitionId works, int turn);
}
