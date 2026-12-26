using System;
using Godot;
using NexusClash.Cards;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored Auction House of a Match mode and the Patents it sells. <see cref="PatentsRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class PatentsDefinition : Resource
{
    /// <summary>Every Patent it may sell.</summary>
    [Export] public CardDefinition[] Catalogue { get; set; } = [];

    /// <summary>What it sells, in the order of their times.</summary>
    [Export] public LotDefinition[] Lots { get; set; } = [];

    /// <summary>How long an auction is open at least, in seconds.</summary>
    [Export] public int OpenSeconds { get; set; }

    /// <summary>How long the others have for the next bid after each one, in seconds.</summary>
    [Export] public int BidSeconds { get; set; }

    /// <summary>The first bid, and how much more each next one is, in Credits.</summary>
    [Export] public int BidStep { get; set; }

    /// <summary>The part of the winning bid that the rivals of the winner share, in thousandths.</summary>
    [Export] public int LosersPerMille { get; set; }

    /// <summary>How often a licence is paid for, in seconds.</summary>
    [Export] public int LicenceSeconds { get; set; }

    /// <summary>The most Credits a licence may cost each time.</summary>
    [Export] public int MostLicenceCredits { get; set; }

    public PatentsRecord ToRecord() => new()
    {
        Catalogue = [.. Array.ConvertAll(Catalogue, patent => patent.ToRecord())],
        Lots = [.. Array.ConvertAll(Lots, lot => lot.ToRecord())],
        OpenSeconds = OpenSeconds,
        BidSeconds = BidSeconds,
        BidStep = BidStep,
        LosersPerMille = LosersPerMille,
        LicenceSeconds = LicenceSeconds,
        MostLicenceCredits = MostLicenceCredits,
    };
}
