using System.Collections.Generic;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.Research;

/// <summary>How far a Side is with a technology.</summary>
public enum TechnologyState
{
    /// <summary>It went the other way at a fork, and never learns it.</summary>
    Closed,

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
/// <param name="Note">What it takes, and how near it is to being cheaper.</param>
/// <param name="Goal">How much of the deed is enough for its Breakthrough; 0 when there is none to be had, or the Side has it already.</param>
/// <param name="IsBroken">Whether the Side has its Breakthrough.</param>
/// <param name="Place">Where it stands in the queue, from 1; 0 for one that doesn't.</param>
/// <param name="PerMinute">The Knowledge it gets in a minute now.</param>
/// <param name="Building">Where it is studied, or was last; none when it lies nowhere.</param>
public readonly record struct TechnologyStatus(TechnologyState State, float Knowledge, TechnologyNoteView Note, int Goal, bool IsBroken, int Place, float PerMinute, EntityId Building)
{
    public int Price => Note.Price;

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
            : notes.OutOfReach.Contains(number) ? TechnologyState.Closed
            : tree[number].Tier > tier ? TechnologyState.NeedsTier
            : !tree.NeedsOf(number, notes.Shown).Except(notes.Known).IsEmpty ? TechnologyState.NeedsOther
            : study != null ? TechnologyState.Begun
            : TechnologyState.Open;
        TechnologyNoteView note = notes.Of(tree, number);
        bool isBroken = notes.Broken.Contains(number);
        int goal = note.Deed is int deed && !isBroken && state is not (TechnologyState.Known or TechnologyState.Closed) ? tree[number].Breakthrough[deed].Goal : 0;
        return new TechnologyStatus(state, study?.Knowledge ?? 0f, note, goal, isBroken, PlaceIn(notes.Queue, number), study?.PerMinute ?? 0f, study?.Building ?? EntityId.None);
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
