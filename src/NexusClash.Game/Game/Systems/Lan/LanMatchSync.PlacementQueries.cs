using System.Collections.Generic;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Net;
using SimulationMatch = NexusClash.Simulation.Matches.Match;

namespace NexusClash.Systems.Lan;

/// <summary>
/// Placement queries (#54): a Guest's placement preview runs from its view, which cannot tell
/// whether the Team's Idle Robots on a footprint have room to step off, as that needs the navmesh.
/// So when its view finds Robots to move there, the Guest asks the Host, whose match answers with
/// its own placement check; the Guest shows that answer for the spot once it is in, and asks again
/// each time a newer snapshot arrives. The Host answers at most
/// <see cref="MaxGuestPlacementQueriesPerTick"/> queries from one Guest a tick and ignores the rest.
/// </summary>
public sealed partial class LanMatchSync
{
    /// <summary>The most placement queries the Host answers from one Guest in one tick: a cursor crosses a few cells a tick at most.</summary>
    public const int MaxGuestPlacementQueriesPerTick = 4;

    /// <summary>On the Host: how many placement queries each Guest asked in the tick <see cref="_queryCountTick"/>.</summary>
    private readonly Dictionary<ulong, int> _queriesThisTick = new();
    private long _queryCountTick = -1;

    /// <summary>On a Guest: what it last asked, at which snapshot's tick, and the Host's latest answer.</summary>
    private PlacementQuery? _askedPlacement;
    private long _askedAtViewTick = -1;
    private PlacementAnswer? _placementAnswer;

    /// <summary>On a Guest: how many placement queries it sent the Host.</summary>
    public int PlacementQueriesSent { get; private set; }

    /// <summary>On the Host: how many placement queries it answered.</summary>
    public int PlacementQueriesAnswered { get; private set; }

    /// <summary>
    /// On a Guest: the Host's answer to <paramref name="query"/> when one is in. Asks the Host when
    /// it has not asked this yet, or asked before the snapshot of <paramref name="viewTick"/>.
    /// </summary>
    public bool TryGetHostPlacement(PlacementQuery query, long viewTick, out PlacementAnswer answer)
    {
        if (_askedPlacement != query || viewTick > _askedAtViewTick)
        {
            AskHost(query, viewTick);
        }

        if (_placementAnswer is PlacementAnswer known && known.Query == query)
        {
            answer = known;
            return true;
        }

        answer = default;
        return false;
    }

    /// <summary>On a Guest: takes the Host's answer to a placement query (as read off the wire).</summary>
    public void ApplyPlacementAnswer(PlacementAnswer answer) => _placementAnswer = answer;

    private void AskHost(PlacementQuery query, long viewTick)
    {
        if (_session == null || _session.Mode != NetworkRole.LanGuest || !_session.IsGameplayReady)
        {
            return;
        }

        _askedPlacement = query;
        _askedAtViewTick = viewTick;
        PlacementQueriesSent++;
        using PacketWriter writer = new(32);
        PlacementQueryCodec.Write(writer, query);
        _session.SendMessageToHost(LanMessages.PlacementQuery, writer);
    }

    private void HandlePlacementQueryReceived(ulong senderClientId, PacketReader reader)
    {
        if (_session == null || _session.Mode != NetworkRole.LanHost)
        {
            return;
        }

        PlacementQuery query = PlacementQueryCodec.ReadQuery(reader);
        if (!TryGetCommandSide(senderClientId, out SideId side) || _match!.Simulation is not SimulationMatch simulation
            || !query.Placement.Rotation.IsDefined()
            || !TakeAllowance(_queriesThisTick, ref _queryCountTick, senderClientId, MaxGuestPlacementQueriesPerTick))
        {
            return;
        }

        PlacementCheck check = simulation.CheckPlacement(side, query.Building, query.Placement);
        PlacementAnswer answer = new(query, _match.CurrentTick, check.Rejection, check.RobotsToMove);
        PlacementQueriesAnswered++;
        using PacketWriter writer = new(32 + (answer.RobotsToMove.Count * 4));
        PlacementQueryCodec.Write(writer, answer);
        _session.SendMessageToGuest(senderClientId, LanMessages.PlacementAnswer, writer);
    }

    private void HandlePlacementAnswerReceived(ulong senderClientId, PacketReader reader) =>
        ApplyPlacementAnswer(PlacementQueryCodec.ReadAnswer(reader));
}
