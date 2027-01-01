using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Wildlife;

namespace NexusClash.Simulation.Bot.Field;

/// <summary>
/// Where a Bot goes beyond its base in a mode without a Market (<see cref="MatchModeRecord.FieldBot"/>): Glades, Map events, neutral peoples and animals. What it remembers is no match state, as with every Bot. It looks round once a second
/// at the same view its player would have, and after each Order it needs a while before the next, longer on an easier level.
/// </summary>
internal sealed class FieldMind(FieldBotRecord rules, BotCharacterRecord level, MatchRandom random)
{
    private readonly GladeDirector _glades = new(random);
    private readonly FieldEventDirector _events = new(random);
    private readonly PeopleDirector _peoples = new(random);
    private readonly RelicDirector _relics = new();
    private readonly RuinDirector _ruins = new(random);
    private readonly HuntDirector _hunts = new();
    private readonly HashSet<EntityId> _abroad = [];
    private double _nextLookAt;
    private double _readyAt;

    /// <summary>Those it has the say over (<see cref="BotWorld.Abroad"/>).</summary>
    public IReadOnlySet<EntityId> Abroad => _abroad;

    /// <summary>The rival that has to be stopped before it wins by Renown; null while none is about to.</summary>
    public SideId? Foremost { get; private set; }

    /// <summary>The animals it knows of that keep others from a Deposit (<see cref="BotWorld.Guards"/>).</summary>
    public IReadOnlyCollection<AnimalGroup> Guards => _hunts.Known;

    public void Tick(BotWorld w, BotCombatDirector combat)
    {
        double now = TickRate.SecondsOf(w.Match.Tick);
        if (now < _nextLookAt || w.Hq is not { IsUnderConstruction: false })
        {
            return;
        }

        _nextLookAt = now + rules.LookSeconds;
        _abroad.RemoveWhere(unit => w.Unit(unit) is not { IsAlive: true } && !w.Match.UnitsInside.Any(inside => inside.Id == unit));
        FieldDesk desk = new(w, rules, level, FieldSight.Of(w.Match, w.Side), _abroad, now);
        Foremost = level.Daring.RenownPerMille > 0 ? desk.NearWinner : null;

        // To run from danger, to go home before a Storm and to let people go needs no thought.
        _glades.Watch(desk, combat);
        _events.Watch(desk);
        _peoples.Watch(desk);
        _ruins.Watch(desk);
        _hunts.Watch(desk, combat);
        if (now < _readyAt || desk.HasActed)
        {
            return;
        }

        _relics.Tick(desk, combat);
        if (!desk.HasActed)
        {
            _events.Tick(desk, combat);
        }

        if (!desk.HasActed)
        {
            _peoples.Tick(desk, combat);
        }

        if (!desk.HasActed)
        {
            _glades.Tick(desk, combat);
        }

        if (!desk.HasActed)
        {
            _ruins.Tick(desk);
        }

        if (!desk.HasActed)
        {
            _hunts.Tick(desk, combat);
        }

        if (desk.HasActed)
        {
            _readyAt = now + level.Daring.PauseSeconds;
        }
    }
}
