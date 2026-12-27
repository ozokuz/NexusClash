using System;
using System.Collections.Generic;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;

namespace NexusClash.Simulation.Orders;

/// <summary>Orders about Map events and Glades.</summary>
public sealed partial record MatchOrder
{
    /// <summary><paramref name="units"/> bring <paramref name="good"/> to the open Map event <paramref name="mapEvent"/>.</summary>
    public static MatchOrder DeliverToEvent(SideId side, IReadOnlyList<EntityId> units, EntityId mapEvent, DefinitionId good) =>
        new(MatchOrderKind.DeliverToEvent, side, units, mapEvent, Definition: good);

    /// <summary><paramref name="units"/> carry home what there is at <paramref name="spot"/> of the open Map event <paramref name="mapEvent"/>, trip after trip.</summary>
    public static MatchOrder FetchFromEvent(SideId side, IReadOnlyList<EntityId> units, EntityId mapEvent, int spot) => new(MatchOrderKind.FetchFromEvent, side, units, mapEvent, Value: spot);

    /// <summary><paramref name="units"/> go to <paramref name="spot"/> of the open Map event <paramref name="mapEvent"/> and stay there.</summary>
    public static MatchOrder AttendEvent(SideId side, IReadOnlyList<EntityId> units, EntityId mapEvent, int spot) => new(MatchOrderKind.AttendEvent, side, units, mapEvent, Value: spot);

    /// <summary><paramref name="count"/> Carts of <paramref name="side"/> bring <paramref name="good"/> to <paramref name="mapEvent"/>; 0 calls them off.</summary>
    public static MatchOrder CartsToEvent(SideId side, EntityId mapEvent, DefinitionId good, int count) => new(MatchOrderKind.CartsToEvent, side, Array.Empty<EntityId>(), mapEvent, Value: count, Definition: good);

    /// <summary><paramref name="side"/> gives answer <paramref name="choice"/> at <paramref name="mapEvent"/>, about <paramref name="point"/> where that matters.</summary>
    public static MatchOrder ChooseAtEvent(SideId side, EntityId mapEvent, int choice, Vector3 point = default) => new(MatchOrderKind.ChooseAtEvent, side, Array.Empty<EntityId>(), mapEvent, point, Value: choice);

    /// <summary><paramref name="unit"/> brings <paramref name="amount"/> of <paramref name="good"/> to <paramref name="people"/> as a gift, and stays there as an envoy.</summary>
    public static MatchOrder SendEnvoy(SideId side, EntityId unit, EntityId people, DefinitionId good, int amount) => new(MatchOrderKind.SendEnvoy, side, [unit], people, Value: amount, Definition: good);

    /// <summary>The envoy of <paramref name="side"/> at <paramref name="people"/> asks for a favour.</summary>
    /// <param name="against">Whom a <see cref="Peoples.FavourKind.Gate"/> is shut to.</param>
    public static MatchOrder AskFavour(SideId side, EntityId people, Peoples.FavourKind kind, SideId? against = null) =>
        new(MatchOrderKind.AskFavour, side, Array.Empty<EntityId>(), people, Value: Peoples.FavourAsk.Of(kind, against));

    /// <summary><paramref name="side"/> offers <paramref name="price"/> at the open Map event <paramref name="mapEvent"/>.</summary>
    public static MatchOrder BidAtEvent(SideId side, EntityId mapEvent, Credits price) => new(MatchOrderKind.BidAtEvent, side, Array.Empty<EntityId>(), mapEvent) { Price = price };

    /// <summary><paramref name="side"/> buys a Claim that a Map event left on sale.</summary>
    public static MatchOrder BuyClaim(SideId side) => new(MatchOrderKind.BuyClaim, side, Array.Empty<EntityId>());

    /// <summary>Opens <paramref name="glade"/> from its edge nearest <paramref name="point"/>.</summary>
    /// <param name="opening">By which way; null for the plain one.</param>
    /// <param name="width">1 or 3 cells.</param>
    public static MatchOrder OpenGlade(SideId side, IReadOnlyList<EntityId> units, EntityId glade, Vector3 point, DefinitionId? opening = null, int width = 1) =>
        new(MatchOrderKind.OpenGlade, side, units, glade, point, Value: width, Definition: opening);

    /// <summary>Listens for the second sign of <paramref name="glade"/>, or names what is inside with what the mode asks for that.</summary>
    public static MatchOrder ListenAtGlade(SideId side, IReadOnlyList<EntityId> units, EntityId glade, bool names = false) =>
        new(MatchOrderKind.ListenAtGlade, side, units, glade, Value: names ? 1 : 0);

    /// <summary>Shuts the gate in the Cover of <paramref name="glade"/>.</summary>
    public static MatchOrder ShutGladeGate(SideId side, IReadOnlyList<EntityId> units, EntityId glade) => new(MatchOrderKind.ShutGladeGate, side, units, glade);

    /// <param name="at">The Camp, or the Glade a Survey party is at.</param>
    /// <param name="byWay">True for the way a technology of the Side taught its crews, false for the plain one.</param>
    public static MatchOrder ChooseInGlade(SideId side, EntityId at, DefinitionId choice, bool byWay = false) => new(MatchOrderKind.ChooseInGlade, side, [], at, Value: byWay ? 1 : 0, Definition: choice);

    public static MatchOrder SendSurvey(SideId side, EntityId unit, EntityId glade, DefinitionId good, int amount) => new(MatchOrderKind.SendSurvey, side, [unit], glade, Value: amount, Definition: good);

    /// <summary>One of <paramref name="units"/> carries <paramref name="burden"/>, which came out of a Glade, to <paramref name="to"/>, or home when that is none.</summary>
    public static MatchOrder CarryBurden(SideId side, IReadOnlyList<EntityId> units, EntityId burden, EntityId to = default) => new(MatchOrderKind.CarryBurden, side, units, burden, Value: to.Value);

    /// <summary>Uses <paramref name="burden"/>, which lies at the Side's own building, for the Goods in it.</summary>
    public static MatchOrder UseBurden(SideId side, EntityId burden) => new(MatchOrderKind.UseBurden, side, Array.Empty<EntityId>(), burden);

    /// <summary>One of <paramref name="units"/> wraps <paramref name="relic"/> of a rival up, or looks whether one of the Side's own is wrapped.</summary>
    public static MatchOrder WrapRelic(SideId side, IReadOnlyList<EntityId> units, EntityId relic) => new(MatchOrderKind.WrapRelic, side, units, relic);

    /// <summary>The kept <paramref name="guardian"/> holds <paramref name="building"/> from now on.</summary>
    public static MatchOrder PostGuardian(SideId side, EntityId guardian, EntityId building) => new(MatchOrderKind.PostGuardian, side, Array.Empty<EntityId>(), building, Value: guardian.Value);

    /// <summary>The fighters among <paramref name="units"/> answer <paramref name="glade"/> with <paramref name="choice"/>, which takes force.</summary>
    public static MatchOrder ForceGlade(SideId side, IReadOnlyList<EntityId> units, EntityId glade, DefinitionId choice) => new(MatchOrderKind.ForceGlade, side, units, glade, Definition: choice);
}
