using System.Collections.Generic;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Definitions;

/// <summary>What a match has from the start, by which a <see cref="CardEffect"/> tells whether it could ever do anything there (<see cref="CardEffect.IsOfUse"/>).</summary>
/// <param name="Factions">Those it is asked for, one for each Side: all that play, or that of one Side alone.</param>
/// <param name="Map">The Map it began on; null for open ground without one.</param>
/// <param name="HasDepositsThatRunOut">Whether anything on the Map can be dug empty.</param>
/// <param name="HasLandings">Whether a Trader has somewhere to land.</param>
/// <param name="HasShocks">Whether its world has shocks and its mode plays them.</param>
/// <param name="Sides">How many Sides play, whoever it is asked for.</param>
/// <param name="HasGlades">Whether closed places lie on the Map that somebody can open.</param>
/// <param name="HasSettlements">Whether anybody lives on the Map who is of no Side.</param>
internal sealed record MatchFacts(MatchDefinitions Definitions, MatchModeRecord Mode, IReadOnlyList<FactionRecord> Factions, GeneratedMap? Map, bool HasDepositsThatRunOut, bool HasLandings, bool HasShocks, int Sides, bool HasGlades, bool HasSettlements);
