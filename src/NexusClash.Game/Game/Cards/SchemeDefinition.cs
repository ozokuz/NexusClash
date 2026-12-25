using System;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Cards;

/// <summary>Editor-authored Scheme: a card and what it costs at the Back Market. <see cref="SchemeRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class SchemeDefinition : Resource
{
    [Export] public CardDefinition? Card { get; set; }

    /// <summary>What it costs a Side in the middle.</summary>
    [Export] public int Credits { get; set; }

    /// <summary>What the owner of the building pays to end it at once; 0 when that can't be done.</summary>
    [Export] public int BuyOffCredits { get; set; }

    /// <summary>What paying <see cref="BuyOffCredits"/> is called on its button, such as "Pay the crew".</summary>
    [Export] public string BuyOffText { get; set; } = string.Empty;

    /// <summary>For how long the Side it is on lets everybody read its Stockpile to end it at once, in seconds; 0 when that can't be done.</summary>
    [Export] public int OpenBooksSeconds { get; set; }

    /// <summary>Where its Tell is found.</summary>
    [Export] public TellPlace Tell { get; set; }

    /// <summary>Its Tell and what the other Side can do about it; its numbers go in as <see cref="DataText"/> says (<see cref="DescribeAnswer"/>).</summary>
    [Export] public string Answer { get; set; } = string.Empty;

    /// <summary>The <see cref="Answer"/> with its numbers.</summary>
    public string DescribeAnswer() => DataText.Fill(Answer, this);

    public SchemeRecord ToRecord() => new()
    {
        Card = Card?.ToRecord() ?? throw new InvalidOperationException("A Scheme has no Card."),
        Credits = Credits,
        BuyOffCredits = BuyOffCredits,
        OpenBooksSeconds = OpenBooksSeconds,
        Tell = Tell,
    };
}
