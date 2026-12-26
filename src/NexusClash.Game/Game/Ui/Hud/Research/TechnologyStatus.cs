using System.Collections.Generic;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.Research;

/// <summary>How far a Side is with a technology.</summary>
public enum TechnologyState
{
    /// <summary>Its Tier is too low for it.</summary>
    NeedsTier,

    /// <summary>It lacks another technology.</summary>
    NeedsOther,

    /// <summary>It could begin with it now.</summary>
    Open,

    /// <summary>It has some Knowledge of it and does something else now.</summary>
    Begun,

    Studied,
    Known,
}

/// <summary>What the research screen says of one technology of one Side.</summary>
/// <param name="Knowledge">What the Side has of it.</param>
/// <param name="Price">What it takes.</param>
/// <param name="Place">Where it stands in the queue, from 1; 0 for one that doesn't.</param>
/// <param name="PerMinute">The Knowledge it gets in a minute now.</param>
/// <param name="Building">Where it is studied, or was last; none when it lies nowhere.</param>
public readonly record struct TechnologyStatus(TechnologyState State, float Knowledge, int Price, int Place, float PerMinute, EntityId Building)
{
    /// <summary>What a Side that notes <paramref name="notes"/> and has reached <paramref name="tier"/> has of technology <paramref name="number"/>.</summary>
    public static TechnologyStatus Of(ResearchTree tree, ResearchNotesView notes, int tier, int number)
    {
        StudyView? study = null;
        foreach (StudyView each in notes.Studies)
        {
            study = each.Technology == number ? each : study;
        }

        TechnologyState state = notes.Known.Contains(number) ? TechnologyState.Known
            : study is { IsOpen: true } ? TechnologyState.Studied
            : tree[number].Tier > tier ? TechnologyState.NeedsTier
            : !tree.NeedsOf(number, notes.Shown).Except(notes.Known).IsEmpty ? TechnologyState.NeedsOther
            : study != null ? TechnologyState.Begun
            : TechnologyState.Open;
        return new TechnologyStatus(state, study?.Knowledge ?? 0f, tree[number].Knowledge, PlaceIn(notes.Queue, number), study?.PerMinute ?? 0f, study?.Building ?? EntityId.None);
    }

    private static int PlaceIn(ValueList<int> queue, int number)
    {
        for (int i = 0; i < queue.Count; i++)
        {
            if (queue[i] == number)
            {
                return i + 1;
            }
        }

        return 0;
    }
}
