using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Bot.Business;

/// <summary>
/// All that a Bot goes by when it deals with Schemes, Tells, shocks and Patents: what its Seat is sent, what everybody can read about the Goods and rules, and its own base. There is no way from here to the match, so
/// nothing behind it can know who sent a Scheme, how strong a shock is that nobody read for it, or which pieces a price counts that aren't there.
/// </summary>
internal interface IDesk
{
    SideId Seat { get; }

    /// <summary>What a player in this Seat has on the screen, at most <see cref="BusinessBotRecord.LookSeconds"/> old.</summary>
    MatchView View { get; }

    MatchDefinitions Definitions { get; }

    EconomyRecord Economy { get; }

    /// <summary>The shocks this world has, both strengths of each.</summary>
    ValueList<ShockRecord> Shocks { get; }

    BusinessBotRecord Rules { get; }

    BotCharacterRecord Character { get; }

    double Seconds { get; }

    double SecondsLeft { get; }

    double Cash { get; }

    double DebtLimit { get; }

    double BasePurse { get; }

    /// <summary>What it lets itself spend on something that soon pays for itself, as with inputs.</summary>
    double QuickPurse { get; }

    double PutAside { get; set; }

    /// <summary>The rival the Bot is buying out; null while it isn't.</summary>
    SideId? Target { get; }

    /// <summary>What a building or its whole base earned a minute when it last worked as usual.</summary>
    double EarningsAt(EntityId building);

    /// <summary>What it gains a minute when one of its factories runs without a crew, as the work is now; 0 for any other building.</summary>
    double CrewlessGainAt(EntityId building);

    double EarningsOfAll { get; }

    /// <summary>The Freight all its work costs a minute.</summary>
    double FreightOfAll { get; }

    int GoodCount { get; }

    int IndexOf(DefinitionId good);

    GoodRecord GoodAt(int index);

    double PriceOf(int index);

    double SaleOf(int index, int amount);

    double CostOf(int index, int amount);

    int ShelfOf(int index);

    /// <summary>How many pieces of the Good its bases make a minute besides what they use; below zero when they have to buy.</summary>
    double PaceOf(int index);

    int StockOf(SideId side, int index);

    /// <summary>How many it has at home that nothing there needs.</summary>
    int SpareOf(int index);

    /// <summary>How many more of it its own Stockpile has room for.</summary>
    int RoomFor(int index);

    /// <summary>What the card does, as everybody can read.</summary>
    CardRecord CardOf(DefinitionId card);

    /// <summary>The preview of a gate there, as a player gets it.</summary>
    (int Own, int Others) FreightPassing(Vector3 place, float width);

    bool Does(MatchOrder order);

    /// <summary>Sends a Worker to stand at <paramref name="place"/> for a while; false when nobody can go.</summary>
    bool SendReader(Vector3 place, double seconds);
}
