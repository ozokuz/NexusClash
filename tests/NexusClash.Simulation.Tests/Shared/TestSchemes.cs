using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Matches in <see cref="TestBuyouts"/>'s Match mode with a Back Market that sells one Scheme that stops a building and one that guards, on flat ground.</summary>
internal static class TestSchemes
{
    public const int RefillSeconds = 6;
    public const int NoticeSeconds = 3;
    public const int StopSeconds = 10;
    public const int BuildingRestSeconds = 20;
    public const int SameSchemeRestSeconds = 30;
    public const float LanternSeenWithin = 8f;

    public static readonly DefinitionId Stop = new("test_stop");

    /// <summary>The same as <see cref="Stop"/> under another name, for rules about one Scheme and another.</summary>
    public static readonly DefinitionId Halt = new("test_halt");
    public static readonly DefinitionId Guard = new("test_guard");

    public static SchemesRecord Schemes { get; } = new()
    {
        Offers = 4,
        MostHeld = 2,
        RefillSeconds = RefillSeconds,
        RichestPerMille = 1500,
        PoorestPerMille = 500,
        BuildingRestSeconds = BuildingRestSeconds,
        SameSchemeRestSeconds = SameSchemeRestSeconds,
        Catalogue = [Stopping(Stop), Stopping(Halt), new SchemeRecord
        {
            Card = new CardRecord { Id = Guard, Target = CardTargetKind.OwnBuilding, Effects = [new GuardBuilding(LanternSeenWithin)] },
            Credits = 90,
        }],
    };

    public static EconomyRecord Economy { get; } = TestBuyouts.Economy with { Schemes = Schemes };

    /// <summary>A match in which every Side has 5000 Credits, and with that the same Worth.</summary>
    public static Match OnFlatGround(MatchFormat format = MatchFormat.FreeForAllThree, bool fogOfWar = false) =>
        TestBuyouts.OnFlatGround(format, fogOfWar, Economy);

    /// <summary>A Metal Factory of <paramref name="side"/> that has Ore for a long time.</summary>
    public static EntityId Factory(Match match, SideId side, Vector3 at)
    {
        TestMatches.SetGoods(match, side, ShippedGoods.Of(ore: 50, wood: 50));
        return match.AddBuilding(side, TestMatches.MetalFactory, at);
    }

    /// <summary>Puts <paramref name="scheme"/> in the pocket of <paramref name="side"/> for nothing.</summary>
    public static void Give(Match match, SideId side, DefinitionId scheme) => match.BackMarket!.PocketOf(side).Add(new HeldScheme(scheme, Credits.Of(Schemes.Find(scheme)!.Credits)));

    public static OrderRejection Buy(Match match, SideId side, DefinitionId? scheme = null)
    {
        StallSlot slot = match.BackMarket!.Slots.First(slot => slot.Scheme != null && (scheme == null || slot.Scheme == scheme));
        return TestMatches.Order(match, side, MatchOrder.BuyScheme(side, slot.Offer)).Rejection;
    }

    public static OrderRejection Play(Match match, SideId side, DefinitionId scheme, EntityId building) =>
        TestMatches.Order(match, side, MatchOrder.PlayScheme(side, scheme, building)).Rejection;

    private static SchemeRecord Stopping(DefinitionId id) => new()
    {
        Card = new CardRecord { Id = id, Target = CardTargetKind.RivalBuilding, NoticeSeconds = NoticeSeconds, Seconds = StopSeconds, Effects = [new StopWork()] },
        Credits = 140,
        BuyOffCredits = 60,
    };
}
