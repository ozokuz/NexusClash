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

/// <summary>Stages the Back Market of Short Economy: a Strike at the player's factory with its Tell, a Watchman at the HQ, one Scheme held and the stall with places sold.</summary>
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
        Buy(match, own, _watchman);
        match.Submit(MatchOrder.PlayScheme(own, _watchman, arena.PlayerHq.Id));
        Buy(match, rival, _strike);
        match.Submit(MatchOrder.PlayScheme(rival, _strike, factory.Id));
        Buy(match, own, _strike);
        match.RunTicks(((MatchConfig.FindCard(_strike)?.NoticeSeconds ?? 0) + 2) * TickRate.TicksPerSecond);
        arena.PlayerInput.Selection.SelectSingleBuilding(factory);
        return lookAtStall ? match.LastView!.Market!.Exchange!.Position.ToGodot() + new Vector3(-1f, 0f, -3f) : factory.GlobalPosition + new Vector3(2f, 0f, 5f);
    }

    private static void Buy(MatchController match, SideId side, DefinitionId scheme)
    {
        // What the stall has is random: with none of these left it is another.
        StallSlot slot = match.Simulation!.BackMarket!.Slots.Where(each => each.Scheme != null).OrderBy(each => each.Scheme == scheme ? 0 : 1).First();
        match.Submit(MatchOrder.BuyScheme(side, slot.Offer));
        match.RunTicks(1);
    }
}
