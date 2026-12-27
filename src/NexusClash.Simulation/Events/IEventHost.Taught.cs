using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Events;

/// <summary>What only Sides can do in a Glade that have learned how (Match.Guardians.cs), and what somebody learns there (Match.Lessons.cs).</summary>
internal partial interface IEventHost
{
    /// <summary>Why <paramref name="side"/> can't take one more guardian home; none when it can.</summary>
    OrderRejection CheckKeeping(SideId side);

    void KeepGuardian(ContestResult result, KeepGuardian kept);

    /// <summary>What <paramref name="side"/> would learn now with <see cref="Effects.FinishTechnology"/>; null when nothing is left.</summary>
    DefinitionId? LessonIn(SideId side, int tier);

    /// <summary>Which of <paramref name="technologies"/> would be cheaper for <paramref name="side"/> now with <see cref="Effects.CheapenTechnology"/>; null for none.</summary>
    DefinitionId? CheaperOf(SideId side, ValueList<DefinitionId> technologies);

    /// <summary>The winner sees what <paramref name="whose"/> has from now on.</summary>
    void ReadRivalBooks(ContestResult result, Whose whose);

    void GiveKnowledge(ContestResult result, int knowledge);

    void FinishTechnology(ContestResult result, int tier, int percent);

    void CheapenTechnology(ContestResult result, ValueList<DefinitionId> technologies, int perMille);
}
