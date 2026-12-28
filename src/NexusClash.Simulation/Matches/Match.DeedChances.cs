using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Glades;
using NexusClash.Simulation.Research;

namespace NexusClash.Simulation.Matches;

/// <summary>Which deeds can be done at all in this match: in its world and mode, on its Map, by a Side's Faction, against those who play. Only what never changes in a match may be asked here.</summary>
public sealed partial class Match
{
    /// <summary>Each Side counts, for each technology, the first deed that it could do here. A technology without one has no Breakthrough, and nobody is told of any.</summary>
    private void StartCountingDeeds()
    {
        foreach (SideId side in _research == null ? [] : _sides)
        {
            SideResearch research = ResearchOf(side)!;
            research.StartCounting([.. research.Tree.Technologies.Select(technology => FirstDeed(side, technology))]);
        }
    }

    private int? FirstDeed(SideId side, TechnologyRecord technology)
    {
        for (int i = 0; i < technology.Breakthrough.Count; i++)
        {
            if (CanDo(side, technology.Breakthrough[i]))
            {
                return i;
            }
        }

        return null;
    }

    private bool CanDo(SideId side, DeedRecord deed) =>
        (deed.Goods.Count == 0 || deed.Goods.Any(Definitions.HasGood))
        && (deed.Span is not (DeedSpan.Storm or DeedSpan.StormSurvived) || _weather != null)
        && CanHappen(side, deed);

    /// <summary>
    /// Whether something of its kind can ever happen to <paramref name="side"/>. A kind that no rule reports yet can't: a card would else promise what nobody can do. Whoever adds the
    /// <see cref="NoteDeed"/> for one adds it here.
    /// </summary>
    private bool CanHappen(SideId side, DeedRecord deed) => deed.Kind switch
    {
        DeedKind.StandWithoutGoods or DeedKind.LoseUnit => true,
        DeedKind.RunOutOfFood => Eats(side),
        DeedKind.RunOutOfPower => Mode.Batteries != null && FactionOf(side).NeedFor(NeedKind.Charge) != null,
        DeedKind.CarryFar => _stores != null,
        DeedKind.JoinLevels => _roads != null && HoistSites.HasAny(Map?.Terrain),
        DeedKind.UseWhatWasCarried => _stores != null && Definitions.Buildings.Any(building => FactionOf(side).CanPlace(building.Id)
            && Definitions.RecipesOf(building.Id).Any(recipe => deed.Goods.Any(good => recipe.Inputs[good] > 0))),
        DeedKind.SupplyWithoutRoad => _stores != null && _roads != null,
        DeedKind.EmptyDeposit => Environment.RawResources.Any(raw => DepositKindOf(raw.Good) == DepositKind.Finite && (deed.Goods.Count == 0 || deed.Goods.Contains(raw.Good)))
            || Environment.Fills.Any(fill => fill.IsGathered && (Mode.DepositGrowth == null || fill.Kind == DepositKind.Finite) && (deed.Goods.Count == 0 || deed.Goods.Contains(fill.Good))),
        DeedKind.WorkWithoutGenerators => Mode.Power != null && CanPlaceAny(side, building => building.Power is { Uses.Amount: > 0 }),
        DeedKind.KeepCrew => CanPlaceAny(side, building => building.IsAutomaticFactory && Definitions.CrewOf(FactionOf(side), building.Id) != null),
        DeedKind.KeepWorking => CanPlaceAny(side, building => building.IsAutomaticFactory),
        DeedKind.OwnOfOneType => CanPlaceAny(side, building => building.IsAutomaticFactory && (building.MaxPerSide == 0 || building.MaxPerSide >= deed.Amount)),
        DeedKind.LoseToFire => CanPlaceAny(side, building => building.Crank != null) || Mode.Workshops?.BurningWaste != null || Mode.Power != null,
        DeedKind.HaveBuildingHitByStorm or DeedKind.LoseBuildingToStorm => StormsHitBuildings(),
        DeedKind.HaveBuildingDamaged => HasEnemies(side) || StormsHitBuildings(),
        DeedKind.StayInTheOpen or DeedKind.PassStormUnharmed => _weather != null && CanStormHarm(side),
        DeedKind.FindFarDeposit => Fog.Enabled && Environment.RawResources.Count > 0 && _sides.Any(other => !AreAllies(side, other)),
        DeedKind.TradeGood => _offers != null && _sides.Count > 1,
        DeedKind.TradeWith => _offers != null && _sides.Count > deed.Amount,
        DeedKind.HelpSettlement => PeopleRules != null,
        DeedKind.LeadRenown => _long != null && _sides.Count > 1,
        DeedKind.SeeRivalColony => Fog.Enabled && _stores != null && _sides.Any(other => !AreAllies(side, other)),
        DeedKind.HoldFarPlace => HasEnemies(side) && _stores != null,
        DeedKind.StayFarAway => HighestUnitCapOf(side) >= deed.Amount || Mode.Tiers != null,
        DeedKind.GatherOutside => _stores != null && (Environment.RawResources.Any(raw => deed.Goods.Count == 0 || deed.Goods.Contains(raw.Good))
            || Environment.Fills.Any(fill => fill.IsGathered && (deed.Goods.Count == 0 || deed.Goods.Contains(fill.Good)))),
        DeedKind.EmptyCatcher => CanPlaceAny(side, building => building.KnowHow?.Catcher != null),
        DeedKind.LoseBuildingToEnemy or DeedKind.SeeEnemyFromHq or DeedKind.LoseUnitInFight => HasEnemies(side),
        DeedKind.LoseLoadedCart or DeedKind.LoseLoadToRobbers or DeedKind.DestroyLoadedCart or DeedKind.BringLoad or DeedKind.HoldGoods or DeedKind.BuildQuickly => CanMoveGoods(side, deed),
        DeedKind.OpenGlade or DeedKind.EmptyGlade => MayMeetGlades(danger: null),
        DeedKind.AnswerGladeUnharmed or DeedKind.FeedGlade => MayMeetGlades(GladeDanger.Perilous),
        DeedKind.CarryFromRivalsGlade => MayMeetGlades(danger: null) && _sides.Any(other => !AreAllies(side, other)),
        _ => false,
    };

    /// <summary>True when Glades of <paramref name="danger"/>, or of any, wait for Camps; without a Map somebody may still put one down.</summary>
    private bool MayMeetGlades(GladeDanger? danger) => GladeRules?.Camp != null && (Map == null || _glades.Exists(glade => danger == null || glade.Danger == danger));

    private bool StormsHitBuildings() => _weather != null && (StrikesOf(Environment.Storm!) != null || (Mode.Power != null && SurgeOf(Environment.Storm!) != null));

    private bool HasEnemies(SideId side) => !Mode.IsCombatOff && _sides.Any(other => !AreAllies(side, other));

    private bool CanPlaceAny(SideId side, System.Func<BuildingRecord, bool> counts) => Definitions.Buildings.Any(building => FactionOf(side).CanPlace(building.Id) && counts(building));
}
