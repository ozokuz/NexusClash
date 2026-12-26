using System;
using System.Linq;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Match;

/// <summary>What there is to learn in the match, for the research screen and the notices.</summary>
public sealed partial class MatchController
{
    /// <summary>Raised when somebody finished a technology or began with one that everybody hears of, or when the viewer's own Team lost what it had studied.</summary>
    public event Action<TickEvent>? ResearchNews;

    /// <summary>The technologies as <paramref name="side"/>'s Faction has them; null in a Match mode without research.</summary>
    public ResearchTree? TreeOf(SideId side) =>
        side == SideId.Neutral || Config == null ? null : Definitions?.RightsOf(Config.FactionOf(side).Id, Config.Mode).Research;

    /// <summary>How many pieces are made in <paramref name="building"/> of what others make one of.</summary>
    public int MasterTimesAt(BuildingView building) => building.KnowHow is { HasMaster: true } ? EffectOf<MasterWorks>(building.Side)?.Times ?? 1 : 1;

    /// <summary>What a technology of this kind does for <paramref name="side"/>, as far as the viewer may know it; null while the Side has learned none.</summary>
    public T? EffectOf<T>(SideId side)
        where T : CardEffect
    {
        if (TreeOf(side) is not ResearchTree tree || LastView?.SideOf(side)?.Research?.Notes is not ResearchNotesView notes)
        {
            return null;
        }

        for (int number = 0; number < tree.Technologies.Count; number++)
        {
            if (notes.Known.Contains(number) && tree[number].Effects.OfType<T>().FirstOrDefault() is T effect)
            {
                return effect;
            }
        }

        return null;
    }
}
