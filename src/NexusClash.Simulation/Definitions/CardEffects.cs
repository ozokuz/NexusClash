namespace NexusClash.Simulation.Definitions;

/// <summary>
/// One thing a card does while it works, with its numbers. The match asks for the effects on a building where a rule needs them (<see cref="Matches.Match"/>, Match.Cards.cs)
/// and picks the behaviour by the record's type, so what played the card makes no difference.
/// </summary>
public abstract record CardEffect;

/// <summary>The building does no work and its crew can't leave it. What it was making keeps its progress.</summary>
public sealed record StopWork : CardEffect;

/// <summary>
/// The next Scheme of a rival on the building, or on one of its Team that touches it, fails and its sender is exposed. That ends the card.
/// </summary>
/// <param name="SeenWithin">How near a rival needs a Unit or a building to see it, in metres.</param>
public sealed record GuardBuilding(float SeenWithin) : CardEffect;

/// <summary>
/// The price of the card's Good goes by another Shelf than the one that is there. One that makes it dearer keeps pieces from sale, and one that makes it cheaper counts pieces that nobody can buy, so that
/// every trade meanwhile is priced and moves the price as always, for everybody and for automatic lines. How many pieces that is follows from the Shelf as it begins and stays so.
/// </summary>
/// <param name="PerMille">What it costs as it begins, in thousandths of what it did.</param>
/// <param name="AfterPerMille">The same for the aftermath (<see cref="CardRecord.AfterSeconds"/>).</param>
public sealed record MovePrice(int PerMille, int AfterPerMille = 1000) : CardEffect;

/// <summary>Shares of the card's Side cost and bring this many thousandths of what they would, for everybody. Its Worth stays, and so does what a buyout pays for them.</summary>
public sealed record MoveSharePrice(int PerMille) : CardEffect;

/// <summary>The ticker writes something that isn't true about what the card is on. Only Spectators are told so.</summary>
public sealed record SpreadFalseNews(FalseNewsKind Kind) : CardEffect;

/// <summary>Whoever played it reads everything the card's Side and its Branches have written down: Credits, Stockpiles, automatic lines and the Schemes it holds.</summary>
public sealed record ReadBooks : CardEffect;

/// <summary>
/// The next trades by hand of the card's Side that everybody hears of are done by a gentleman nobody knows: Shares, and Goods in lots the ticker writes about. Not even a Broker's Office reads the
/// name, and nobody sees whose the Shares are that he bought, until the last of them ends the card.
/// </summary>
/// <param name="Trades">How many.</param>
/// <param name="TellSeconds">How long after each of them the Tell is there.</param>
public sealed record HideTrades(int Trades, int TellSeconds) : CardEffect;

/// <summary>What <see cref="SpreadFalseNews"/> says. Resources hold the numbers: append only.</summary>
public enum FalseNewsKind
{
    /// <summary>A Trader brings the card's Good. It reads just as a true one does.</summary>
    ShipComing = 0,

    /// <summary>The card's Side is in trouble.</summary>
    SideInTrouble = 1,
}
