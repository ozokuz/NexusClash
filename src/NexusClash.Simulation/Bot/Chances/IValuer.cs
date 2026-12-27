using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Bot.Chances;

/// <summary>What things are worth to one Bot now, in Credits: at the Market where there is one, and else by what everything normally costs.</summary>
internal interface IValuer
{
    /// <summary>What it reckons things are worth that have no price.</summary>
    WorthGuessRecord Guesses { get; }

    BotDaringRecord Daring { get; }

    /// <summary>How long the match goes on at most.</summary>
    double SecondsLeft { get; }

    /// <summary>What it would have of <paramref name="goods"/> as a gift.</summary>
    double WorthOf(GoodAmount goods);

    /// <summary>What it would have of <paramref name="card"/>, played on <paramref name="good"/> where it is about one, or on whatever of its own it does most for.</summary>
    double WorthOf(CardRecord card, DefinitionId? good);

    /// <summary>What the Goods for <paramref name="building"/> are worth.</summary>
    double WorthOf(DefinitionId building);

    /// <summary>What one more Claim is worth; 0 where there are none.</summary>
    double ClaimWorth { get; }

    /// <summary>What it reckons a point of Renown is worth now, before its own likes.</summary>
    double RenownWorth { get; }
}
