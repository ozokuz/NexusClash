using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Bot;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Runner;
using NexusClash.Simulation.Tests.Shared;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Tests.Bot;

/// <summary>A 1v1 on flat ground where a Bot plays Cyan, with its Hero standing beside its Hero building in the middle.</summary>
internal sealed class BotHeroStage
{
    private readonly MatchRunner _runner;
    private readonly EntityId _hero;

    public BotHeroStage(DefinitionId faction, DefinitionId home, MatchDefinitions? definitions = null)
    {
        Match = TestHeroes.Match(faction, definitions: definitions);
        // Beside the HQ's rally point, so the Hero has nowhere to go.
        Home = Match.AddBuilding(SideId.Cyan, home, new Vector3(-22f, 0f, -29f));
        TestHeroes.RunSeconds(Match, 0.2f);
        _hero = Match.HeroOf(SideId.Cyan).Unit;
        Match.GetUnit(_hero).Position = Origin;
        _runner = new MatchRunner(Match, [Bot], record: false);
    }

    /// <summary>Where the Bot's Units gather.</summary>
    public static Vector3 Origin => new(-22f, 0f, -22f);

    public Match Match { get; }
    public MatchBot Bot { get; } = new(SideId.Cyan);
    public EntityId Home { get; }
    public List<string> Casts { get; } = [];

    public UnitState Hero => TestHeroes.HeroOf(Match)!;

    /// <summary>Puts a Unit at <paramref name="offset"/> from where the Hero stands.</summary>
    public EntityId Spawn(SideId side, DefinitionId unit, Vector3 offset) => Match.SpawnUnit(side, unit, Origin + offset);

    public void Run(float seconds)
    {
        for (int tick = 0; tick < seconds * TickRate.TicksPerSecond; tick++)
        {
            Casts.AddRange(_runner.Step().Events.OfType<AbilityCast>().Select(cast => cast.Ability.Value));
        }
    }
}
