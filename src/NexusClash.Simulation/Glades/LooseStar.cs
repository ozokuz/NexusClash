using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Glades;

/// <summary>What of a star everybody can see through every Fog. The numbers are part of the wire format.</summary>
public enum StarKind
{
    /// <summary>It drifts over the Map and burns what is below.</summary>
    Adrift = 0,

    /// <summary>It burns on one spot, on the ground.</summary>
    Fire = 1,

    /// <summary>It hangs on new chains and works for a Side.</summary>
    Bound = 2,

    /// <summary>A spark of it in a lantern, wherever that is.</summary>
    Lantern = 3,
}

/// <summary>A star, or a spark of one, that nothing holds any more.</summary>
/// <param name="Target">The building it drifts to; none for a fire, which stays where it is.</param>
/// <param name="Damage">What it takes off everything below it each second.</param>
/// <param name="SecondsLeft">How long it burns once it is there.</param>
internal readonly record struct LooseStar(Vector3 Position, EntityId Target, int Damage, float Radius, int SecondsLeft)
{
    public static LooseStar Walk(IStateWalker walker, LooseStar star)
    {
        (Vector3 position, int target, int damage, float radius, int left) = (star.Position, star.Target.Value, star.Damage, star.Radius, star.SecondsLeft);
        walker.Walk(ref position);
        walker.Walk(ref target);
        walker.Walk(ref damage);
        walker.Walk(ref radius);
        walker.Walk(ref left);
        return new LooseStar(position, new EntityId(target), damage, radius, left);
    }
}

/// <summary>A star that goes from Side to Side and is worth less each time.</summary>
/// <param name="Hands">How many have it one after the other, with <paramref name="Holder"/>: the last one pays for the damage.</param>
/// <param name="NextAt">The tick in which the next has it.</param>
/// <param name="Price">What that one pays for it, in Credits.</param>
/// <param name="Card">What it does for whoever has it.</param>
internal readonly record struct PassedStar(EntityId Glade, SideId Holder, int Hands, long NextAt, int Price, DefinitionId Card)
{
    public static PassedStar Walk(IStateWalker walker, PassedStar star)
    {
        (int glade, int holder, int hands, long nextAt, int price, DefinitionId card) = (star.Glade.Value, (int)star.Holder, star.Hands, star.NextAt, star.Price, star.Card);
        walker.Walk(ref glade);
        walker.Walk(ref holder);
        walker.Walk(ref hands);
        walker.Walk(ref nextAt);
        walker.Walk(ref price);
        walker.Walk(ref card);
        return new PassedStar(new EntityId(glade), (SideId)holder, hands, nextAt, price, card);
    }
}
