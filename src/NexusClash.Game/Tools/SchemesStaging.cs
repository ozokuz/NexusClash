using System.Linq;
using Godot;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>Stages the Back Market of Short Economy: a Strike at the player's factory with its Tell, a Watchman at the HQ, one Scheme held and the stall with a place sold; or everything that isn't what it seems at once.</summary>
internal static class SchemesStaging
{
    private static readonly DefinitionId _strike = new("strike");
    private static readonly DefinitionId _watchman = new("watchman");

    /// <summary>Plays on until the Strike has begun, and returns the point to look at: the stall, or the player's struck factory, which is selected.</summary>
    public static Vector3 Stage(ArenaBuildResult arena, SideId own, SideId rival, bool lookAtStall)
    {
        MatchController match = arena.MatchController;
        Building factory = ParityUiStaging.PlaceCompleted(match, BuildingIds.RobotFactory, arena.PlayerHq.GlobalPosition + new Vector3(1.5f, 0f, 8.5f))!;
        // A rival has to have found the factory to do anything to it.
        MatchStaging.SpawnUnit(match, rival, UnitIds.Worker, factory.GlobalPosition + new Vector3(4f, 0f, 1f));
        match.Simulation!.GiveScheme(own, _watchman);
        match.Submit(MatchOrder.PlayScheme(own, _watchman, arena.PlayerHq.Id));
        match.Simulation.GiveScheme(rival, _strike);
        match.Submit(MatchOrder.PlayScheme(rival, _strike, factory.Id));
        StallSlot slot = match.Simulation.BackMarket!.Slots.First(each => each.Scheme != null);
        match.Submit(MatchOrder.BuyScheme(own, slot.Offer));
        match.RunTicks(((MatchConfig.FindCard(_strike)?.NoticeSeconds ?? 0) + 2) * TickRate.TicksPerSecond);
        arena.PlayerInput.Selection.SelectSingleBuilding(factory);
        return lookAtStall ? match.LastView!.Market!.Exchange!.Position.ToGodot() + new Vector3(-1f, 0f, -3f) : factory.GlobalPosition + new Vector3(2f, 0f, 5f);
    }

    /// <summary>Plays one Scheme of every kind that works without a building on <paramref name="own"/>'s Match and has a gentleman buy a Share, seen by the player or, in a Spectator's match, with the truth.</summary>
    public static Vector3 StageLies(ArenaBuildResult arena, SideId own, SideId rival, SideId third)
    {
        MatchController match = arena.MatchController;
        Play(match, third, "straw_buyer", scheme => MatchOrder.PlaySchemeOnSide(third, scheme, third));
        match.Submit(MatchOrder.BuyShare(third, rival, null, Credits.Of(9999)));
        Play(match, rival, "false_shortage", scheme => MatchOrder.PlaySchemeOnGood(rival, scheme, 1));
        Play(match, rival, "phantom_ship", scheme => MatchOrder.PlaySchemeOnGood(rival, scheme, 3));
        Play(match, rival, "planted_rumour", scheme => MatchOrder.PlaySchemeOnSide(rival, scheme, own));
        Play(match, rival, "leaked_books", scheme => MatchOrder.PlaySchemeOnSide(rival, scheme, own));
        Play(match, own, "leaked_books", scheme => MatchOrder.PlaySchemeOnSide(own, scheme, rival));
        match.RunTicks(2 * TickRate.TicksPerSecond);
        return match.LastView!.Market!.Exchange!.Position.ToGodot() + new Vector3(0f, 0f, -3f);
    }

    private static void Play(MatchController match, SideId side, string scheme, System.Func<DefinitionId, MatchOrder> order)
    {
        match.Simulation!.GiveScheme(side, new DefinitionId(scheme));
        match.Submit(order(new DefinitionId(scheme)));
        match.RunTicks(1);
    }
}
