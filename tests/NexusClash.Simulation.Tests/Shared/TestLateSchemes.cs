using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;

namespace NexusClash.Simulation.Tests.Shared;

/// <summary>Matches in <see cref="TestSchemes"/>'s Match mode whose Back Market sells a Scheme for each effect on land, on buildings and on the paperwork of a Side, beside those that stop and guard a building.</summary>
internal static class TestLateSchemes
{
    public const int Seconds = 12;
    public const int WorkerSeconds = 4;
    public const int HeroSeconds = 2;
    public const float GateWidth = 3f;
    public const int NoneCredits = 80;
    public const int InsuredCredits = 110;
    public const int RestSeconds = 6;

    public static readonly DefinitionId Forgery = new("test_forgery");
    public static readonly DefinitionId Gate = new("test_gate");
    public static readonly DefinitionId Search = new("test_search");
    public static readonly DefinitionId Closed = new("test_closed");
    public static readonly DefinitionId Policy = new("test_policy");
    public static readonly DefinitionId Overtime = new("test_overtime");
    public static readonly DefinitionId Party = new("test_party");

    public static SchemesRecord Schemes { get; } = TestSchemes.Schemes with
    {
        Catalogue =
        [
            .. TestSchemes.Schemes.Catalogue,
            Scheme(Forgery, CardTargetKind.RivalPlace, TellPlace.Building, new HoldPlace(), new EndWhenRead(WorkerSeconds, HeroSeconds, 3f)),
            Scheme(Gate, CardTargetKind.Ground, TellPlace.Ground, new TollFreight(1000, GateWidth), new EndWhenRead(WorkerSeconds, HeroSeconds, 3f)),
            Scheme(Search, CardTargetKind.RivalSide, TellPlace.Hq, new TakeHeldScheme(NoneCredits)),
            Scheme(Closed, CardTargetKind.AnySide, TellPlace.None, new CloseShareTrade()),
            Scheme(Policy, CardTargetKind.OwnSide, TellPlace.None, new InsureClosings(InsuredCredits)),
            Scheme(Overtime, CardTargetKind.OwnBuilding, TellPlace.None, new ChangeSpeed(2000, 0)),
            Scheme(Party, CardTargetKind.OwnSide, TellPlace.None, new MoveSharePrice(1250), new ChangeSpeed(500)),
        ],
    };

    public static EconomyRecord Economy { get; } = TestSchemes.Economy with { Schemes = Schemes, TickerLength = 12 };

    /// <summary>Every Side has 5000 Credits.</summary>
    public static Match OnFlatGround(MatchFormat format = MatchFormat.FreeForAllThree, bool fogOfWar = false) => TestBuyouts.OnFlatGround(format, fogOfWar, Economy);

    public static OrderRejection PlayAt(Match match, SideId sender, DefinitionId scheme, EntityId place)
    {
        match.GiveScheme(sender, scheme);
        return TestSchemes.Play(match, sender, scheme, place);
    }

    public static OrderRejection PlayOn(Match match, SideId sender, DefinitionId scheme, SideId target) => TestMarketSchemes.PlayOn(match, sender, scheme, target);

    public static OrderRejection PlayOn(Match match, SideId sender, DefinitionId scheme, Vector3 ground)
    {
        match.GiveScheme(sender, scheme);
        return TestMatches.Order(match, sender, MatchOrder.PlaySchemeOnGround(sender, scheme, ground)).Rejection;
    }

    /// <summary>The cards <paramref name="side"/> is sent.</summary>
    public static DefinitionId[] CardsSeenBy(Match match, SideId side) => [.. TestDeals.Seen(match, side).Cards.Select(card => card.Card)];

    private static SchemeRecord Scheme(DefinitionId id, CardTargetKind target, TellPlace tell, params CardEffect[] effects) => new()
    {
        Card = new CardRecord
        {
            Id = id,
            Target = target,
            NoticeSeconds = effects.Any(effect => effect is TakeHeldScheme) ? TestSchemes.NoticeSeconds : 0,
            Seconds = Seconds,
            AfterSeconds = effects.Any(effect => effect is ChangeSpeed { AfterPerMille: 0 }) ? RestSeconds : 0,
            Effects = [.. effects],
        },
        Credits = 100,
        Tell = tell,
    };
}
