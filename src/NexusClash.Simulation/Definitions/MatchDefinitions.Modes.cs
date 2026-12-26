using System;
using System.Collections.Generic;

namespace NexusClash.Simulation.Definitions;

/// <summary>The Match modes a match can be played in.</summary>
public sealed partial class MatchDefinitions
{
    private readonly Dictionary<DefinitionId, MatchModeRecord> _modesById;

    /// <summary>The Match modes a match may name; never empty. The first is the default.</summary>
    public ValueList<MatchModeRecord> Modes { get; }

    /// <summary>The Match mode <paramref name="id"/>, or the default one when none is named. Throws when there is no such mode.</summary>
    public MatchModeRecord ModeOrDefault(DefinitionId? id)
    {
        if (id is not { } named)
        {
            return Modes[0];
        }

        return _modesById.TryGetValue(named, out MatchModeRecord? mode)
            ? mode
            : throw new ArgumentException($"The match has no Match mode \"{named}\".", nameof(id));
    }

    private void ValidateModes()
    {
        if (Modes.Count == 0)
        {
            throw new ArgumentException("The match has no Match mode to play.");
        }

        foreach (MatchModeRecord mode in Modes)
        {
            if (!Enum.IsDefined(mode.Victory) || !Enum.IsDefined(mode.Logistics))
            {
                throw new ArgumentException($"Match mode \"{mode.Id}\" names no victory rule or no logistics.");
            }

            if (!(mode.RecipeSwitchSeconds >= 0f))
            {
                throw new ArgumentException($"Match mode \"{mode.Id}\" switches recipes in {mode.RecipeSwitchSeconds} seconds.");
            }

            foreach (DefinitionId building in mode.Buildings)
            {
                RequireBuilding(building, $"Match mode \"{mode.Id}\"");
            }

            if (mode.DepositGrowth is { } growth
                && !(growth is { HealthyShare: > 0f and < 1f, ReturnShare: > 0f and <= 1f, RefillSeconds: > 0f, SlowRefillSeconds: > 0f, ReturnSeconds: > 0f, SteadySeconds: > 0f }))
            {
                throw new ArgumentException($"Match mode \"{mode.Id}\" lets Deposits grow by a share or in a time that can't be.");
            }

            ValidateEconomy(mode);
            ValidateBuyouts(mode);
            ValidateLand(mode);
            ValidateNeighbourhood(mode);
            ValidateDeals(mode);
            ValidateSchemes(mode);
            ValidatePatents(mode);
            ValidateShockRules(mode);
            RequireCardNamesApart(mode);
            ValidateBusinessBot(mode);
        }
    }

    private static void ValidateBusinessBot(MatchModeRecord mode)
    {
        if (mode.BusinessBot is not { } bot)
        {
            return;
        }

        if (mode.Economy == null || bot.Characters.Count == 0 || !(bot.DecisionSeconds > 0f))
        {
            throw new ArgumentException($"The Bots of Match mode \"{mode.Id}\" need a Market, a character and a time between decisions.");
        }

        if (bot.SellOffRoomOneIn < 1 || bot.RunnersOneIn < 1 || bot.RaceShelfOneIn < 1 || bot.RumourShelfOneIn < 1 || bot.ContractPauseSeconds < 1)
        {
            throw new ArgumentException($"A share of one in so many of the Bots of Match mode \"{mode.Id}\", or their pause between purchases, is below 1.");
        }

        HashSet<DefinitionId> named = [];
        foreach (BotCharacterRecord character in bot.Characters)
        {
            if (!named.Add(character.Id))
            {
                throw new ArgumentException($"Match mode \"{mode.Id}\" has two Bot characters \"{character.Id}\".");
            }
        }
    }
}
