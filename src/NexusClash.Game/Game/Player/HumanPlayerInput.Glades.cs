using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities;
using NexusClash.Entities.Units;
using NexusClash.Glades;
using NexusClash.Glades.Openings;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Orders;
using NexusClash.World;

namespace NexusClash.Player;

/// <summary>Glades for the local player: a click on one picks it for its card, a right-click on its Cover sends the selected Workers to open it there, and the card's buttons send them to do the rest.</summary>
public sealed partial class HumanPlayerInput
{
    private const string SelectWorkers = "Select the Workers to send first";

    /// <summary>The Glade whose card the player wants to read; none for no Glade.</summary>
    public EntityId PickedGlade { get; private set; }

    /// <summary>Raised for each click on a Glade, also on the same one again, and when the player lets go of it.</summary>
    public event Action? GladePicked;

    public void PickGlade(EntityId glade)
    {
        if (PickedGlade != glade || !glade.IsNone)
        {
            PickedGlade = glade;
            GladePicked?.Invoke();
        }
    }

    /// <summary>What a right-click at <paramref name="point"/> does to a Glade there; empty without its Cover or a selected Worker.</summary>
    public string GladeHintAt(Vector3 point) =>
        ActiveMatch is { HasMatchEnded: false } match && SelectedWorkers(match).Count is > 0 and int workers && CoverAt(match, point) is GladeView glade && PlainOpeningOf(match, glade) is GladeOpeningDefinition opening
            ? $"Right-click to have {(workers == 1 ? "it" : $"all {workers}")} open a way in here ({opening.DisplayName})" : string.Empty;

    /// <summary>Sends the selected Workers to open <paramref name="glade"/>, or says why not.</summary>
    /// <param name="point">Where; null for the edge nearest them.</param>
    public void OpenGlade(EntityId glade, string opening, int width, Vector3? point = null)
    {
        if (WorkersForGlade() is List<Unit> workers)
        {
            Vector3 at = point ?? workers[0].GlobalPosition;
            PingOrder(MatchOrderKind.OpenGlade, null, point ?? ActiveMatch!.LastView!.Glades!.Find(glade)?.Position.ToGodot() ?? at);
            GiveGladeOrder(MatchOrder.OpenGlade(LocalSide, IdsOf(workers), glade, at.ToNumerics(), new DefinitionId(opening), width));
        }
    }

    /// <summary>Sends one of the selected Workers to listen for the second sign, or to name what is inside exactly.</summary>
    public void ListenAtGlade(EntityId glade, bool names)
    {
        if (WorkersForGlade() is List<Unit> workers)
        {
            GiveGladeOrder(MatchOrder.ListenAtGlade(LocalSide, IdsOf(workers), glade, names));
        }
    }

    /// <summary>Sends one of the selected Workers to shut the gate in the Cover of <paramref name="glade"/>.</summary>
    public void ShutGladeGate(EntityId glade)
    {
        if (WorkersForGlade() is List<Unit> workers)
        {
            GiveGladeOrder(MatchOrder.ShutGladeGate(LocalSide, IdsOf(workers), glade));
        }
    }

    /// <summary>Sends the first of the selected Workers to the called <paramref name="glade"/> with <paramref name="amount"/> of <paramref name="good"/> on its cart.</summary>
    public void SendSurvey(EntityId glade, DefinitionId good, int amount)
    {
        if (WorkersForGlade() is List<Unit> workers)
        {
            GiveGladeOrder(MatchOrder.SendSurvey(LocalSide, workers[0].Id, glade, good, amount));
        }
    }

    /// <summary>Sends the selected fighters to answer <paramref name="glade"/> by force.</summary>
    public void ForceGlade(EntityId glade, DefinitionId choice)
    {
        if (ActiveMatch is MatchController match)
        {
            EntityId[] units = [.. _selection.SelectedUnits.Select(unit => unit.Id)];
            if (RefusalToGiveOrders() is string refusal || (units.Length == 0 && (refusal = "Select fighters to send first").Length > 0))
            {
                match.ReportRefusal(refusal);
                return;
            }

            SetRetrainJob(null);
            GiveGladeOrder(MatchOrder.ForceGlade(LocalSide, units, glade, choice));
        }
    }

    /// <summary>One of the selected Workers brings <paramref name="burden"/> home.</summary>
    public void CarryHome(EntityId burden)
    {
        if (WorkersForGlade() is List<Unit> workers)
        {
            GiveGladeOrder(MatchOrder.CarryBurden(LocalSide, IdsOf(workers), burden));
        }
    }

    /// <summary>One of the selected Workers wraps <paramref name="relic"/> up, or looks at it at home.</summary>
    public void WrapRelic(EntityId relic)
    {
        if (WorkersForGlade() is List<Unit> workers)
        {
            GiveGladeOrder(MatchOrder.WrapRelic(LocalSide, IdsOf(workers), relic));
        }
    }

    /// <summary>Takes a right-click at <paramref name="point"/> as an Order to open the Cover there; false when there is none or nobody selected can.</summary>
    private bool TryRightClickGlade(Vector3 point)
    {
        if (RefusalToGiveOrders() != null || ActiveMatch is not MatchController match || SelectedWorkers(match).Count == 0 || CoverAt(match, point) is not GladeView glade || PlainOpeningOf(match, glade) is not GladeOpeningDefinition opening)
        {
            return false;
        }

        OpenGlade(glade.Id, opening.Id, 1, point);
        return true;
    }

    /// <summary>Picks the Glade under a click on bare ground, and lets go of the one before; anything that stands there comes first. True when Workers are selected that the card's buttons can send, so that they stay so.</summary>
    private bool TryClickGladeAt(Vector2 screenPos)
    {
        bool isHit = PlayerWorldPicking.TryRaycastWorld(_mainCamera, screenPos, out Node? under, out Vector3 point);
        bool isGround = PlayerWorldPicking.FindAncestor<SideEntity>(under) == null && (isHit || PlayerWorldPicking.TryIntersectGround(_mainCamera, screenPos, ActiveMatch?.Map?.Terrain, out point));
        GladeView? glade = isGround ? GladeAt(ActiveMatch, point) : null;
        PickGlade(glade?.Id ?? EntityId.None);
        return glade != null && SelectedWorkers(ActiveMatch!).Count > 0;
    }

    private List<Unit>? WorkersForGlade()
    {
        if (ActiveMatch is not MatchController match)
        {
            return null;
        }

        List<Unit> workers = SelectedWorkers(match);
        if (RefusalToGiveOrders() is string refusal || (workers.Count == 0 && (refusal = SelectWorkers).Length > 0))
        {
            match.ReportRefusal(refusal);
            return null;
        }

        SetRetrainJob(null);
        return workers;
    }

    private void GiveGladeOrder(MatchOrder order) => ActiveMatch!.Submit(order, outcome => ActiveMatch?.ReportRefusal(OrderRejectionText.Format(outcome)));

    private static EntityId[] IdsOf(List<Unit> units) => [.. units.Select(unit => unit.Id)];

    private static GladeView? GladeAt(MatchController? match, Vector3 point) =>
        match?.LastView?.Glades?.All.FirstOrDefault(each => each.Screen() is var screen && screen.CellAt(point.ToNumerics()) is >= 0 and int cell && (screen.IsOfRing(cell) || screen.IsInside(cell)));

    /// <summary>The Glade whose Cover stands at <paramref name="point"/> as far as the player knows.</summary>
    private static GladeView? CoverAt(MatchController match, Vector3 point) =>
        match.LastView?.Glades?.All.FirstOrDefault(glade => glade.Screen() is var screen && screen.CellAt(point.ToNumerics()) is >= 0 and int cell && screen[cell]);

    /// <summary>The way in that needs nothing but hands; null in a mode where Survey parties open Glades.</summary>
    private static GladeOpeningDefinition? PlainOpeningOf(MatchController match, GladeView glade) =>
        match.Config.GladesPlayed is not { Survey: null } ? null : match.Config.FindGladeCover(glade.Cover) is GladeCoverDefinition { Openings.Length: > 0 } cover ? cover.Openings[0] : null;
}
