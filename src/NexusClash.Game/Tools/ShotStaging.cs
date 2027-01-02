using System;
using System.Linq;
using Godot;
using NexusClash.Match;
using NexusClash.World;

namespace NexusClash.Tools;

/// <summary>
/// Who stages the match shots whose names begin with a prefix: picks the Factions, the Environment or the Match mode the match scene is then set up with, and
/// stages the shot in it, with Goods of its own, returning the point to look at. A Faction, Hero, Environment or part of a Match mode with shots of its own is a row here.
/// </summary>
internal sealed record ShotStaging(string Prefix, Action<string> ChooseFactions, Func<ArenaBuildResult, string, Vector3> Stage)
{
    /// <summary>Builds the match scene of a shot that needs more than its Factions chosen; null for the usual one.</summary>
    public Func<Node, string, NavSceneRoot>? Build { get; init; }

    /// <summary>What to do once the HUD has its size, such as opening a panel; null for nothing.</summary>
    public Action<NavSceneRoot, string>? Settle { get; init; }

    /// <summary>The first one that fits counts, so the Heroes whose Faction doesn't stage them stand before it.</summary>
    private static readonly ShotStaging[] _all =
    [
        new(HeroStaging.ShotPrefix, HeroStaging.ChooseFaction, HeroStaging.Stage),
        new(ElaranStaging.ShotPrefix, _ => ElaranStaging.ChooseFactions(), ElaranStaging.Stage),
        new(GrizzikStaging.ShotPrefix, _ => SnaggletoothStaging.ChooseFactions(), GrizzikStaging.Stage),
        new(FizzStaging.ShotPrefix, _ => SnaggletoothStaging.ChooseFactions(), FizzStaging.Stage),
        new(SnaggletoothStaging.ShotPrefix, _ => SnaggletoothStaging.ChooseFactions(), SnaggletoothStaging.Stage),
        new(GorrakaiStaging.ShotPrefix, GorrakaiStaging.ChooseFactions, GorrakaiStaging.Stage),
        new(CinderhoardStaging.ShotPrefix, _ => CinderhoardStaging.ChooseFactions(), CinderhoardStaging.Stage),
        new(BlackquillStaging.ShotPrefix, _ => BlackquillStaging.ChooseFactions(), BlackquillStaging.Stage),
        new(CombholdStaging.ShotPrefix, _ => CombholdStaging.ChooseFactions(), CombholdStaging.Stage),
        new(MineralPlanetStaging.ShotPrefix, _ => MineralPlanetStaging.ChooseEnvironment(), MineralPlanetStaging.Stage) { Settle = MineralPlanetStaging.Settle },
        new(LongFrostStaging.ShotPrefix, LongFrostStaging.ChooseMatch, LongFrostStaging.Stage) { Settle = LongFrostStaging.Settle },
        new(BreakerFieldsStaging.ShotPrefix, BreakerFieldsStaging.ChooseMatch, BreakerFieldsStaging.Stage) { Settle = BreakerFieldsStaging.Settle },
        new(WildlifeStaging.ShotPrefix, WildlifeStaging.ChooseMatch, WildlifeStaging.Stage) { Settle = WildlifeStaging.Settle },
        new(WorldLookStaging.ShotPrefix, WorldLookStaging.ChooseMatch, WorldLookStaging.Stage) { Settle = WorldLookStaging.Settle },
        .. MarketStaging.Shots.Select(shot => new ShotStaging(shot, _ => { }, MarketStaging.Stage) { Build = MarketStaging.BuildMatch, Settle = MarketStaging.Settle }),
        .. UiStatesStaging.Shots.Select(shot => new ShotStaging(shot, UiStatesStaging.ChooseMatch, UiStatesStaging.Stage) { Settle = UiStatesStaging.Settle }),
        new(BusyMinuteStaging.ShotPrefix, BusyMinuteStaging.ChooseMatch, BusyMinuteStaging.Stage) { Build = BusyMinuteStaging.BuildMatch, Settle = BusyMinuteStaging.Settle },
        .. LongBusyStaging.Shots.Select(shot => new ShotStaging(shot, LongBusyStaging.ChooseMatch, LongBusyStaging.Stage) { Settle = LongBusyStaging.Settle }),
        .. BuyoutStaging.Shots.Select(shot => new ShotStaging(shot, _ => { }, BuyoutStaging.Stage) { Build = BuyoutStaging.BuildMatch, Settle = BuyoutStaging.Settle }),
        .. LongBuildStaging.Shots.Select(shot => new ShotStaging(shot, LongBuildStaging.ChooseMode, LongBuildStaging.Stage) { Settle = LongBuildStaging.Settle }),
        .. LongStoresStaging.Shots.Select(shot => new ShotStaging(shot, LongBuildStaging.ChooseMode, LongStoresStaging.Stage) { Settle = LongStoresStaging.Settle }),
        .. CartStaging.Shots.Reverse().Select(shot => new ShotStaging(shot, _ => CartStaging.ChooseMatch(), CartStaging.Stage) { Settle = CartStaging.Settle }),
        .. RaidStaging.Shots.Select(shot => new ShotStaging(shot, _ => CartStaging.ChooseMatch(), RaidStaging.Stage)),
        .. SupplyStaging.Shots.Select(shot => new ShotStaging(shot, _ => SupplyStaging.ChooseMatch(), SupplyStaging.Stage)),
        new(RoadStaging.ShotPrefix, RoadStaging.ChooseMatch, RoadStaging.Stage) { Settle = RoadStaging.Settle },
        new(PowerStaging.ShotPrefix, PowerStaging.ChooseMatch, PowerStaging.Stage) { Settle = PowerStaging.Settle },
        new(BatteryStaging.ShotPrefix, BatteryStaging.ChooseMatch, BatteryStaging.Stage),
        new(WorkshopStaging.ShotPrefix, WorkshopStaging.ChooseMatch, WorkshopStaging.Stage) { Settle = WorkshopStaging.Settle },
        new(PeopleStaging.ShotPrefix, PeopleStaging.ChooseMatch, PeopleStaging.Stage) { Settle = PeopleStaging.Settle },
        new(TradeStaging.ShotPrefix, TradeStaging.ChooseMatch, TradeStaging.Stage) { Settle = TradeStaging.Settle },
        new(MoodStaging.ShotPrefix, PeopleStaging.ChooseMatch, MoodStaging.Stage) { Settle = MoodStaging.Settle },
        new(NeedStaging.ShotPrefix, BatteryStaging.ChooseMatch, NeedStaging.Stage) { Settle = NeedStaging.Settle },
        new(PostStaging.ShotPrefix, PostStaging.ChooseMatch, PostStaging.Stage) { Settle = PostStaging.Settle },
        new(TierStaging.ShotPrefix, TierStaging.ChooseMatch, TierStaging.Stage) { Settle = TierStaging.Settle },
        new(KnowHowStaging.ShotPrefix, KnowHowStaging.ChooseMatch, KnowHowStaging.Stage),
        new(SettlementStaging.ShotPrefix, SettlementStaging.ChooseMatch, SettlementStaging.Stage),
        new(StatecraftStaging.ShotPrefix, SettlementStaging.ChooseMatch, StatecraftStaging.Stage) { Settle = StatecraftStaging.Settle },
        new(LearningStaging.ShotPrefix, LearningStaging.ChooseMatch, LearningStaging.Stage),
        new(WorksStaging.ShotPrefix, WorksStaging.ChooseMatch, WorksStaging.Stage) { Settle = WorksStaging.Settle },
        new(SurvivalStaging.ShotPrefix, SettlementStaging.ChooseMatch, SurvivalStaging.Stage),
        new(ResearchScreenStaging.ShotPrefix, ResearchScreenStaging.ChooseMatch, ResearchScreenStaging.Stage) { Settle = ResearchScreenStaging.Settle },
        new(AirStaging.ShotPrefix, AirStaging.ChooseMatch, AirStaging.Stage) { Settle = AirStaging.Settle },
        new(LeeStaging.ShotPrefix, WeatherStaging.ChooseMatch, LeeStaging.Stage) { Settle = LeeStaging.Settle },
        new(WeatherStaging.ShotPrefix, WeatherStaging.ChooseMatch, WeatherStaging.Stage) { Settle = WeatherStaging.Settle },
        new(MapEventStaging.ShotPrefix, MapEventStaging.ChooseMatch, MapEventStaging.Stage) { Settle = MapEventStaging.Settle },
        new(GladeStaging.ShotPrefix, GladeStaging.ChooseMatch, GladeStaging.Stage) { Settle = GladeStaging.Settle },
        new(GladeReachStaging.ShotPrefix, GladeStaging.ChooseMatch, GladeReachStaging.Stage) { Settle = GladeStaging.Settle },
        new(PerilStaging.ShotPrefix, PerilStaging.ChooseMatch, PerilStaging.Stage) { Settle = PerilStaging.Settle },
        new(CombinedGladeStaging.ShotPrefix, CombinedGladeStaging.ChooseMatch, CombinedGladeStaging.Stage) { Settle = CombinedGladeStaging.Settle },
        new(LongEventStaging.ShotPrefix, LongEventStaging.ChooseMatch, LongEventStaging.Stage) { Settle = LongEventStaging.Settle },
        new(PeoplesStaging.ShotPrefix, PeoplesStaging.ChooseMatch, PeoplesStaging.Stage),
        new(PeoplesStaging.PanelPrefix, PeoplesStaging.ChooseMatch, PeoplesStaging.Stage) { Settle = PeoplesStaging.Settle },
        new(ClaimsStaging.ClaimsShot, _ => ClaimsStaging.ChooseShortEconomy(), ClaimsStaging.Stage),
        new(NeighbourhoodStaging.PreviewShot, _ => ClaimsStaging.ChooseShortEconomy(), NeighbourhoodStaging.Stage),
        new(NeighbourhoodStaging.FenceShot, _ => ClaimsStaging.ChooseShortEconomy(), NeighbourhoodStaging.Stage),
    ];

    /// <summary>Who stages <paramref name="shotId"/>; null for a shot of the plain HUD, a screen or an entity.</summary>
    public static ShotStaging? For(string shotId) => _all.FirstOrDefault(staging => shotId.StartsWith(staging.Prefix, StringComparison.Ordinal));
}
