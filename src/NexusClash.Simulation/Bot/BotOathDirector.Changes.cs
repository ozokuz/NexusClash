using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Oaths;

namespace NexusClash.Simulation.Bot;

/// <summary>When the Bot changes the Oath it has sworn, and for which.</summary>
internal sealed partial class BotOathDirector
{
    /// <summary>
    /// The number, from 1, of the likeliest Oath the sworn one can still be changed for. Null while the sworn one goes well
    /// enough, or when none is likely enough to swear.
    /// </summary>
    public int? BetterOath(BotWorld w, BotCombatDirector combat)
    {
        if (_sworn == null || w.Match.OathsOf(w.Side) is not SideOaths own || w.Roster.Faction.Oaths is not OathsRecord rule || !IsFallingBehind(w, own, _sworn))
        {
            return null;
        }

        int? best = null;
        float likeliest = 0f;
        for (int i = 0; i < own.Others.Count; i++)
        {
            if (rule.OathOf(own.Others[i]) is OathRecord oath && ChanceOf(w, combat, oath) is float chance && chance > likeliest && chance >= w.Tuning.OathMinChance)
            {
                best = i + 1;
                likeliest = chance;
            }
        }

        return best;
    }

    /// <summary>True when much more of the time is gone than of the task is done. Once an enemy is hurt with nobody lost, or the ground is held, only time is needed.</summary>
    private static bool IsFallingBehind(BotWorld w, SideOaths own, OathRecord oath)
    {
        bool onlyNeedsTime = oath.Task switch
        {
            OathTask.LoseNobody => own.Count > 0,
            OathTask.HoldGround => own.HeldTicks > 0,
            _ => false,
        };
        float gone = 1f - (own.TicksLeft / (float)SideOaths.TicksOf(oath.Seconds));
        float done = oath.Task is OathTask.LoseNobody or OathTask.HoldGround ? 0f : own.Count / (float)oath.Count;
        return !onlyNeedsTime && gone - done > w.Tuning.OathChangeLag;
    }
}
