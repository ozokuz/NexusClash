using System.Collections.Generic;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Ui.Hud.Research;

/// <summary>
/// The question before a fork: whoever begins with one way never learns the other, so the first press only says what closes, and the second does it. A queue asks as well, as nobody is asked
/// when its turn comes.
/// </summary>
public sealed partial class ResearchScreen
{
    /// <summary>What the player is asked about; it is gone as soon as they pick, open or close anything.</summary>
    private (int Number, bool IsForQueue)? _question;

    /// <summary>True while the screen waits for a yes or no.</summary>
    public bool IsAsking => _question != null;

    /// <summary>True when the player has said yes to what closes with <paramref name="order"/>, or nothing does. Otherwise it asks.</summary>
    private bool MayClose(IReadOnlyList<int> order, int number, bool isForQueue, ResearchTree tree, ResearchNotesView notes)
    {
        if (_question == (number, isForQueue) || ClosedWith(order, tree, notes).IsEmpty)
        {
            _question = null;
            return true;
        }

        _question = (number, isForQueue);
        Refresh();
        return false;
    }

    /// <summary>What the question on screen is about; empty when there is none.</summary>
    private TechnologySet AskedAbout(ResearchTree tree, ResearchNotesView? notes, int picked)
    {
        if (_question is not (int number, bool isForQueue) || notes == null || number != picked)
        {
            _question = null;
            return default;
        }

        TechnologySet closes = ClosedWith(isForQueue ? WithNeeds(tree, notes, number) : [number], tree, notes);
        _question = closes.IsEmpty ? null : _question;
        return closes;
    }

    private static TechnologySet ClosedWith(IReadOnlyList<int> order, ResearchTree tree, ResearchNotesView notes)
    {
        TechnologySet closes = default;
        foreach (int each in order)
        {
            closes = closes.Or(tree.ClosedBy(each, notes.Shown));
        }

        return closes.Except(notes.OutOfReach);
    }

    /// <summary>Takes the question back; false when there is none.</summary>
    private bool SayNo()
    {
        if (_question == null)
        {
            return false;
        }

        _question = null;
        Refresh();
        return true;
    }

    private bool SayYes()
    {
        if (_question is not (_, bool isForQueue))
        {
            return false;
        }

        if (isForQueue)
        {
            QueuePick();
        }
        else
        {
            StudyPick();
        }

        return true;
    }
}
