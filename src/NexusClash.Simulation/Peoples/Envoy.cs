using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Peoples;

/// <summary>What an envoy can ask of the people it stays with (<see cref="SendEnvoys"/>). Sent and saved in Keyframes: append only.</summary>
public enum FavourKind
{
    /// <summary>In the Storm of this Weather cycle the Units of its Side are dry at the settlement.</summary>
    Shelter = 1,

    /// <summary>Its Side sees who comes and goes at every settlement.</summary>
    Guide = 2,

    /// <summary>The settlement takes nothing from one rival, and won't like it more.</summary>
    Gate = 3,
}

/// <summary>How an Order says which favour it is about, and against whom.</summary>
public static class FavourAsk
{
    private const int Sides = 16;

    /// <param name="against">The rival a <see cref="FavourKind.Gate"/> is shut to; null for the others.</param>
    public static int Of(FavourKind kind, SideId? against = null) => (int)kind + (Sides * (against is SideId side ? (int)side + 1 : 0));

    internal static (FavourKind Kind, SideId? Against) Read(int value) => ((FavourKind)(value % Sides), value >= Sides ? (SideId)((value / Sides) - 1) : null);
}

/// <summary>A favour a people does for a Side.</summary>
/// <param name="Against">The rival of a <see cref="FavourKind.Gate"/>; <see cref="SideId.Neutral"/> for the others.</param>
/// <param name="Until">The last Weather cycle in which it does.</param>
/// <param name="Range">How far from a settlement it reaches, in metres; 0 where that doesn't matter.</param>
internal readonly record struct Favour(FavourKind Kind, SideId For, SideId Against, int Until, float Range)
{
    public static Favour Walk(IStateWalker walker, Favour favour)
    {
        int kind = (int)favour.Kind;
        int by = (int)favour.For;
        int against = (int)favour.Against;
        int until = favour.Until;
        float range = favour.Range;
        walker.Walk(ref kind);
        walker.Walk(ref by);
        walker.Walk(ref against);
        walker.Walk(ref until);
        walker.Walk(ref range);
        return new Favour((FavourKind)kind, (SideId)by, (SideId)against, until, range);
    }
}

/// <summary>A Worker that stays at the settlement of a people and speaks for its Side.</summary>
/// <param name="Good">What it brought, and how much: only a richer gift sends it home.</param>
/// <param name="FavoursLeft">How many favours it can still ask for.</param>
/// <param name="Voice">By how much more its people seem to like its Side, when it is about their flag.</param>
internal readonly record struct Envoy(EntityId Unit, SideId Side, DefinitionId Good, int Amount, int FavoursLeft, int Voice)
{
    public static Envoy? Walk(IStateWalker walker, Envoy? envoy)
    {
        bool isThere = envoy != null;
        walker.Walk(ref isThere);
        if (!isThere)
        {
            return null;
        }

        (EntityId unit, SideId side, DefinitionId good, int amount, int favours, int voice) = envoy ?? default;
        walker.Walk(ref unit);
        walker.Walk(ref side);
        walker.Walk(ref good);
        walker.Walk(ref amount);
        walker.Walk(ref favours);
        walker.Walk(ref voice);
        return new Envoy(unit, side, good, amount, favours, voice);
    }
}

/// <summary>A Worker on its way to become the envoy at <paramref name="People"/>: it fetches the whole gift at <paramref name="Source"/>, a building of its Side, and carries it there.</summary>
internal readonly record struct EnvoyErrand(EntityId Unit, SideId Side, EntityId People, DefinitionId Good, int Amount, EntityId Source, bool HasGift) : IEventErrand
{
    public static EnvoyErrand Walk(IStateWalker walker, EnvoyErrand errand)
    {
        (EntityId unit, SideId side, EntityId people, DefinitionId good, int amount, EntityId source, bool hasGift) = errand;
        walker.Walk(ref unit);
        walker.Walk(ref side);
        walker.Walk(ref people);
        walker.Walk(ref good);
        walker.Walk(ref amount);
        walker.Walk(ref source);
        walker.Walk(ref hasGift);
        return new EnvoyErrand(unit, side, people, good, amount, source, hasGift);
    }
}
