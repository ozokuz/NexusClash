using System.Linq;
using NexusClash.Simulation.Events;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Glades;

namespace NexusClash.Simulation.Matches;

/// <summary>What the Door That Knocks does beside sending somebody out: who knows of all Relics, and who opened which lock.</summary>
public sealed partial class Match
{
    /// <summary>A bit for each Side that knows where every Relic is.</summary>
    private int _toldOfRelics;

    private bool IsToldOfRelics(SideId side)
    {
        if (_toldOfRelics == 0)
        {
            return false;
        }

        foreach (SideId each in _sides)
        {
            if ((_toldOfRelics & (1 << (int)each)) != 0 && AreAllies(each, side))
            {
                return true;
            }
        }

        return false;
    }

    void IEventHost.TellOfRelics(ContestResult result, Whose whose)
    {
        foreach (SideId side in SidesOf(result, whose))
        {
            _toldOfRelics |= 1 << (int)side;
            TellEverybody(ForbiddenNewsKind.RelicsTold, side, result.Glade);
        }
    }

    void IEventHost.OpenLock(ContestResult result, OpenLock opened)
    {
        if (result.Glade is not GladeState glade || glade.Answers.Count < opened.Locks)
        {
            return;
        }

        foreach (EventEffect effect in opened.Last)
        {
            effect.Apply(this, result);
        }

        foreach (GladeAnswer before in glade.Answers.Take(opened.Locks - 1).Where(answer => !IsOutOfPlay(answer.Side)))
        {
            foreach (EventEffect effect in opened.Others)
            {
                effect.Apply(this, new ContestResult([new ContestStanding(before.Side, 1, 1)]) { Glade = glade, PerMille = result.PerMille });
            }
        }
    }
}
