using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored numbers of what one kind of Bot dares at Glades, at Map events and among neutral peoples. <see cref="BotDaringRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class BotDaringDefinition : Resource
{
    /// <summary>How highly it thinks of what a Glade or an event could bring it, in thousandths of what that is worth.</summary>
    [Export] public int NervePerMille { get; set; } = 1000;

    /// <summary>How much it counts on what it only guesses, such as what is in a Glade it knows by its sign, in thousandths.</summary>
    [Export] public int GuessPerMille { get; set; } = 1000;

    /// <summary>The most white stones at the edge of a Glade that it still goes into.</summary>
    [Export] public GladeDanger MostDanger { get; set; } = GladeDanger.Quiet;

    /// <summary>True when it knows what the second sign of a Glade can mean; false when it goes by the white stones alone.</summary>
    [Export] public bool ReadsSigns { get; set; }

    /// <summary>To how many of a thousand chances it gets round at all.</summary>
    [Export] public int HeedPerMille { get; set; } = 1000;

    /// <summary>How long it takes at least to make up its mind about one, in seconds.</summary>
    [Export] public int LeastSeconds { get; set; }

    /// <summary>How long it takes at most, in seconds.</summary>
    [Export] public int MostSeconds { get; set; }

    /// <summary>How long it waits after one Order there before it gives the next, in seconds.</summary>
    [Export] public int PauseSeconds { get; set; }

    /// <summary>The most Workers it has at Glades and events at the same time.</summary>
    [Export] public int MostHands { get; set; }

    /// <summary>In how many of a thousand cases it takes what it could have by breaking its word or by robbing somebody.</summary>
    [Export] public int DeceitPerMille { get; set; }

    /// <summary>In how many of a thousand cases it takes good money from strangers without asking what they want with it.</summary>
    [Export] public int TrustPerMille { get; set; }

    /// <summary>How many neutral peoples it tries to please at the same time; 0 when it leaves them alone.</summary>
    [Export] public int Courts { get; set; }

    /// <summary>What a point of Renown is worth to it, in thousandths of what others reckon.</summary>
    [Export] public int RenownPerMille { get; set; } = 1000;

    public BotDaringRecord ToRecord() => new()
    {
        NervePerMille = NervePerMille,
        GuessPerMille = GuessPerMille,
        MostDanger = MostDanger,
        ReadsSigns = ReadsSigns,
        HeedPerMille = HeedPerMille,
        LeastSeconds = LeastSeconds,
        MostSeconds = MostSeconds,
        PauseSeconds = PauseSeconds,
        MostHands = MostHands,
        DeceitPerMille = DeceitPerMille,
        TrustPerMille = TrustPerMille,
        Courts = Courts,
        RenownPerMille = RenownPerMille,
    };
}
