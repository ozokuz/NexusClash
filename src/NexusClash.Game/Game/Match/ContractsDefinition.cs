using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored contract board of a Match mode. <see cref="ContractsRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class ContractsDefinition : Resource
{
    /// <summary>How many contracts are open to sign at once.</summary>
    [Export] public int Offers { get; set; }

    /// <summary>When the first ones are put up, in seconds of match time.</summary>
    [Export] public int OpensAtSeconds { get; set; }

    /// <summary>How long the board waits after a signature before it fills up again, in seconds.</summary>
    [Export] public int RefillSeconds { get; set; }

    /// <summary>The least and most a contract's Goods are worth at their normal price, in Credits. All offers lie in here, whatever they ask for.</summary>
    [Export] public int LeastWorth { get; set; }

    /// <summary>See <see cref="LeastWorth"/>.</summary>
    [Export] public int MostWorth { get; set; }

    /// <summary>The least and most it pays for each piece, in thousandths of the Good's normal price.</summary>
    [Export] public int LeastPricePerMille { get; set; }

    /// <summary>See <see cref="LeastPricePerMille"/>.</summary>
    [Export] public int MostPricePerMille { get; set; }

    /// <summary>The least and most time from when a contract is put up to when it is due, in seconds.</summary>
    [Export] public int LeastTermSeconds { get; set; }

    /// <summary>See <see cref="LeastTermSeconds"/>.</summary>
    [Export] public int MostTermSeconds { get; set; }

    /// <summary>An offer nobody signed makes way for another when it is due within this many seconds.</summary>
    [Export] public int LastCallSeconds { get; set; }

    /// <summary>What a Side pays that fails, in thousandths of what the contract would have paid.</summary>
    [Export] public int PenaltyPerMille { get; set; }

    public ContractsRecord ToRecord() => new()
    {
        Offers = Offers,
        OpensAtSeconds = OpensAtSeconds,
        RefillSeconds = RefillSeconds,
        LeastWorth = LeastWorth,
        MostWorth = MostWorth,
        LeastPricePerMille = LeastPricePerMille,
        MostPricePerMille = MostPricePerMille,
        LeastTermSeconds = LeastTermSeconds,
        MostTermSeconds = MostTermSeconds,
        LastCallSeconds = LastCallSeconds,
        PenaltyPerMille = PenaltyPerMille,
    };
}
