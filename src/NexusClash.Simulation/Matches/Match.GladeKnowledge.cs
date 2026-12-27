using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Glades;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Who knows what of a Glade. This is the only place that decides it, and views, Orders and Bots all ask here, so nothing about the inside gets out before a Side may know. Partners know what either does.
/// </summary>
public sealed partial class Match
{
    /// <summary>True when <paramref name="side"/> has seen how many white stones stand at the edge of <paramref name="glade"/>, or was told of it with its call.</summary>
    internal bool KnowsDanger(SideId side, GladeState glade)
    {
        if (IsCalled(glade) || KnowsOpen(side, glade) || KnowsContent(side, glade))
        {
            return true;
        }

        float reach = (glade.Screen.Cells - 1) * 0.5f * BuildGrid.CellSize;
        for (int i = 0; i < 8; i++)
        {
            if (HasSeen(side, glade.Position + (new Vector3((float)SimMath.Cos(i * SimMath.Pi / 4.0), 0f, (float)SimMath.Sin(i * SimMath.Pi / 4.0)) * reach)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True when <paramref name="side"/> knows of a way into <paramref name="glade"/>: its Team opened it or sees the lane, or it was called.</summary>
    internal bool KnowsOpen(SideId side, GladeState glade) => glade.IsOpen && (GladeRules!.Survey != null || AreAllies(side, glade.OpenedBy) || _sides.Any(each => AreAllies(each, side) && glade.IsKnownOpenTo(each)));

    /// <summary>True when <paramref name="side"/> knows the second sign of <paramref name="glade"/>: somebody listened, it was called, or it knows more than that.</summary>
    internal bool KnowsSign(SideId side, GladeState glade) => IsCalled(glade) || KnowsContent(side, glade) || _sides.Any(each => AreAllies(each, side) && glade.WasHeardBy(each));

    /// <summary>True when <paramref name="side"/> knows exactly what is inside <paramref name="glade"/>: it was told, or somebody of its Team looked.</summary>
    internal bool KnowsContent(SideId side, GladeState glade) => _sides.Any(each => AreAllies(each, side) && (glade.WasNamedTo(each) || glade.WasSeenBy(each)));

    /// <summary>True when Workers of <paramref name="side"/> hear all that is inside a closed Glade, and not just its second sign.</summary>
    internal bool HearsAllOfGlades(SideId side) => HasEffect<ReadClosedGlades>(side);

    /// <summary>True when <paramref name="side"/> has learned that <paramref name="choice"/> can be made at all, and is of the Faction it is for.</summary>
    internal bool IsKnownTo(SideId side, GladeChoiceRecord choice) => (choice.Faction == null || choice.Faction == FactionOf(side).Id) && choice.Effects.All(effect => effect.IsKnownTo(this, side));

    /// <summary>True when <paramref name="side"/> knows how things stand inside <paramref name="glade"/>: its Camps, their bars, and what was chosen. Where parties are called everybody follows it.</summary>
    internal bool SeesInto(SideId side, GladeState glade) => KnowsOpen(side, glade) && KnowsContent(side, glade)
        && (GladeRules!.Survey != null || Fog.CellAt(side, glade.Position) == VisibilityState.Visible || CampOf(glade, side) != null);

    internal bool IsCalled(GladeState glade) => glade.NoticeAt is long notice && _tick >= notice;

    private bool HasSeen(SideId side, Vector3 position) => Fog.CellAt(side, position) != VisibilityState.Unexplored;

    /// <summary>Notes, for each Side, which cells of the Cover it sees to be gone and whether it sees the inside. Nobody sees into a closed one, even without Fog of war.</summary>
    private void LookIntoGlade(GladeState glade)
    {
        if (glade.Cuts.Count == 0 && !glade.IsOpen)
        {
            return;
        }

        foreach (SideId side in _sides)
        {
            bool[] known = glade.KnownCuts[(int)side] ??= new bool[glade.Screen.Count];
            foreach (int cell in glade.Cuts)
            {
                known[cell] |= !known[cell] && Fog.CellAt(side, glade.Screen.CenterOf(cell)) == VisibilityState.Visible;
            }

            LookAtGate(glade, side, known);
            if (glade.IsOpen && !glade.IsKnownOpenTo(side) && HasWayIn(glade.Screen, cell => glade.Screen.IsOfRing(cell) && !known[cell]))
            {
                glade.NoteOpenTo(side);
            }

            if (glade.IsOpen && !glade.WasSeenBy(side) && Fog.CellAt(side, glade.Position) == VisibilityState.Visible)
            {
                glade.NoteSeen(side);
                glade.NoteOpenTo(side);
            }
        }
    }
}
