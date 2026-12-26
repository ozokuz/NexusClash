using System.Collections.Generic;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Simulation.Definitions;

/// <summary>What a match has from the start, by which a <see cref="CardEffect"/> tells whether it could ever do anything there (<see cref="CardEffect.IsOfUse"/>).</summary>
/// <param name="Factions">Those that play, one for each Side.</param>
/// <param name="Map">The Map it began on; null for open ground without one.</param>
/// <param name="HasDepositsThatRunOut">Whether anything on the Map can be dug empty.</param>
/// <param name="HasLandings">Whether a Trader has somewhere to land.</param>
/// <param name="HasShocks">Whether its world has shocks and its mode plays them.</param>
internal sealed record MatchFacts(MatchDefinitions Definitions, MatchModeRecord Mode, IReadOnlyList<FactionRecord> Factions, GeneratedMap? Map, bool HasDepositsThatRunOut, bool HasLandings, bool HasShocks);
