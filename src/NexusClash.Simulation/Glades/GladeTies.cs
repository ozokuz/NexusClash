using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Glades;

/// <summary><paramref name="Side"/> will be told exactly what is inside <paramref name="Count"/> closed Glades, the nearest to <paramref name="From"/> or the next that are called: at once, or when the next Calm begins.</summary>
internal readonly record struct GladeNews(SideId Side, int Count, Vector3 From, bool WaitsForCalm)
{
    public static GladeNews Walk(IStateWalker walker, GladeNews news)
    {
        int side = (int)news.Side;
        int count = news.Count;
        Vector3 from = news.From;
        bool waits = news.WaitsForCalm;
        walker.Walk(ref side);
        walker.Walk(ref count);
        walker.Walk(ref from);
        walker.Walk(ref waits);
        return new GladeNews((SideId)side, count, from, waits);
    }
}

/// <summary>Somebody from a Glade who lives on the steps of <paramref name="Side"/>'s HQ until it builds a home for them. That weighs <paramref name="Steps"/> steps on its mood.</summary>
internal readonly record struct GladeGuest(SideId Side, DefinitionId Guest, int Steps)
{
    public static GladeGuest Walk(IStateWalker walker, GladeGuest guest)
    {
        int side = (int)guest.Side;
        DefinitionId who = guest.Guest;
        int steps = guest.Steps;
        walker.Walk(ref side);
        walker.Walk(ref who);
        walker.Walk(ref steps);
        return new GladeGuest((SideId)side, who, steps);
    }
}

/// <summary>A kind of people that never talks to <paramref name="Side"/> again in this match.</summary>
internal readonly record struct GladeGrudge(SideId Side, DefinitionId People)
{
    public static GladeGrudge Walk(IStateWalker walker, GladeGrudge grudge)
    {
        int side = (int)grudge.Side;
        DefinitionId people = grudge.People;
        walker.Walk(ref side);
        walker.Walk(ref people);
        return new GladeGrudge((SideId)side, people);
    }
}
