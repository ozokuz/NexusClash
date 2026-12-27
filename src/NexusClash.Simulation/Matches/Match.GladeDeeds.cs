using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Units;

namespace NexusClash.Simulation.Matches;

/// <summary>What Sides do with Glades that is a deed (<see cref="DeedKind"/>).</summary>
public sealed partial class Match
{
    /// <summary>More than any Breakthrough asks for.</summary>
    private const int EnoughForAnyDeed = 1000;

    /// <summary>Remembers that somebody of its Side was hurt in the open Glade <paramref name="unit"/> stands in, until that is over.</summary>
    private void NoteHarmInGlade(UnitState unit)
    {
        if (_glades.Count == 0 || unit.Side == SideId.Neutral)
        {
            return;
        }

        foreach (GladeState glade in _glades)
        {
            if (glade is { IsOpen: true, IsOver: false } && glade.Screen.CellAt(unit.Position) >= 0)
            {
                glade.NoteHarmed(unit.Side);
            }
        }
    }

    /// <summary><paramref name="side"/> gave the answer <paramref name="choice"/>, of which <paramref name="paid"/> was used up.</summary>
    private void NoteGladeAnswered(GladeState glade, GladeChoiceRecord choice, SideId side, GoodAmounts paid)
    {
        if (glade.Danger == GladeDanger.Perilous && (!glade.HasClockRun || choice.HoldsToClock) && !glade.WasHarmed(side))
        {
            NoteDeed(side, DeedKind.AnswerGladeUnharmed, what: glade.Id.Value);
        }

        bool hasAttacked = _creatures.Exists(creature => creature.Glade == glade.Id && creature.LastHitBy == side);
        foreach (GoodAmount good in glade.Danger == GladeDanger.Perilous && choice.IsPeaceful && !hasAttacked ? paid : [])
        {
            NoteDeed(side, DeedKind.FeedGlade, what: glade.Id.Value, good: good.Good);
        }

        if (glade.IsOver)
        {
            bool isFirstOfWorst = glade.Danger == GladeDanger.Forbidden && !_glades.Exists(other => other != glade && other is { Danger: GladeDanger.Forbidden, IsOver: true, Answers.Count: > 0 });
            NoteDeed(side, DeedKind.EmptyGlade, isFirstOfWorst ? EnoughForAnyDeed : 1, what: glade.Id.Value);
        }
    }

    /// <summary><paramref name="unit"/> takes up something that lies in a Glade: that is a deed while a rival has a Camp in it.</summary>
    private void NoteTakenFromGlade(UnitState unit)
    {
        if (_glades.Count > 0 && WantsDeed(unit.Side, DeedKind.CarryFromRivalsGlade) && _glades.Find(glade => glade.Screen.CellAt(unit.Position) >= 0) is GladeState glade
            && _sides.Any(side => !AreAllies(side, unit.Side) && CampOf(glade, side) != null))
        {
            NoteDeed(unit.Side, DeedKind.CarryFromRivalsGlade, what: glade.Id.Value);
        }
    }
}
