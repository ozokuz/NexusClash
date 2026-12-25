using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Economy;

/// <summary>How far a trade over the fence has come.</summary>
public enum FenceState : byte
{
    /// <summary>Two buildings touch and one makes what the other uses; nobody offered anything.</summary>
    Possible = 0,

    /// <summary>One of the two Sides offers it.</summary>
    Offered = 1,

    /// <summary>Both agreed, and the Good goes over the fence.</summary>
    Running = 2,
}

/// <summary>
/// A <see cref="Good"/> that goes straight from the <see cref="Maker"/> of one Side to the <see cref="User"/> of another beside it, at the
/// Market's price but past the Exchange. It is between the two: nobody else but Spectators is told, and either ends it at any time.
/// </summary>
/// <param name="MakerSide">Who owned the maker when it was offered; it ends with a new owner.</param>
/// <param name="UserSide">Who owned the user when it was offered.</param>
/// <param name="OfferedBy">Which of the two offered it.</param>
public sealed record FenceTrade(EntityId Maker, EntityId User, DefinitionId Good, SideId MakerSide, SideId UserSide, SideId OfferedBy, FenceState State)
{
    /// <summary>True for the same Good between the same buildings, however far it has come.</summary>
    public bool IsOver(EntityId maker, EntityId user, DefinitionId good) => Maker == maker && User == user && Good == good;

    public bool IsBetween(SideId side) => MakerSide == side || UserSide == side;

    internal static FenceTrade Walk(IStateWalker walker, FenceTrade? trade)
    {
        int maker = trade?.Maker.Value ?? 0;
        int user = trade?.User.Value ?? 0;
        DefinitionId good = trade?.Good ?? default;
        int makerSide = (int)(trade?.MakerSide ?? default);
        int userSide = (int)(trade?.UserSide ?? default);
        int offeredBy = (int)(trade?.OfferedBy ?? default);
        int state = (int)(trade?.State ?? default);
        walker.Walk(ref maker);
        walker.Walk(ref user);
        walker.Walk(ref good);
        walker.Walk(ref makerSide);
        walker.Walk(ref userSide);
        walker.Walk(ref offeredBy);
        walker.Walk(ref state);
        return new FenceTrade(new EntityId(maker), new EntityId(user), good, (SideId)makerSide, (SideId)userSide, (SideId)offeredBy, (FenceState)state);
    }
}
