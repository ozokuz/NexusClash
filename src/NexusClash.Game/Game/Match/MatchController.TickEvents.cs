using System;
using System.Collections.Generic;
using Godot;
using NexusClash.App;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Combat;
using NexusClash.World;

namespace NexusClash.Match;

/// <summary>
/// Plays the match's tick events on the views, filtered to what the local viewer saw
/// (<see cref="Observer"/>): shots become tracers and audio (<see cref="CombatEffects"/>; the LAN
/// Host keeps every event for its Guests' snapshots), hits show on their target's view, and a Combat unit that stopped
/// reports why. Defeats and the match's end play last (<see cref="PlayDefeats"/>, <see cref="PlayMatchEnded"/>).
/// </summary>
public sealed partial class MatchController
{
    /// <summary>
    /// True while ticks run only to reach a point (a Replay seek's fast-forward): their shots, hits
    /// and deaths play no effects, and the views just redraw where the ticks left them.
    /// </summary>
    public bool EffectsSuppressed { get; set; }

    /// <summary>Raised when the local viewer saw a Hero use an ability.</summary>
    public event Action<AbilityCast>? AbilityCastSeen;

    /// <summary>Raised when the local viewer saw a Cranked building explode, while the views still hold it.</summary>
    public event Action<BuildingExploded>? ExplosionSeen;

    /// <summary>Raised when the local viewer saw an Accumulator burst, while the views still hold it.</summary>
    public event Action<AccumulatorBurst>? AccumulatorBurstSeen;

    /// <summary>Raised when somebody blew up a rock, which everybody hears.</summary>
    public event Action<RockBlownUp>? RockBlastSeen;

    /// <summary>Raised when the local viewer saw a destroyed building go up with what lay in it, while the views still hold it.</summary>
    public event Action<BuildingBurned>? BurningSeen;

    /// <summary>Raised when the local viewer saw a shot burst: where it landed and how far around it hurts.</summary>
    public event Action<Vector3, float>? ShotBurstSeen;

    /// <summary>Raised when the local viewer saw something of a Hero's blow up.</summary>
    public event Action<AbilityBlast>? AbilityBlastSeen;

    /// <summary>Raised when the local viewer hears that Goods were stolen: its own Side's, or as a Spectator anyone's.</summary>
    public event Action<GoodsStolen>? GoodsStolenSeen;

    /// <summary>Raised when the local viewer hears that somebody begins to rob a building or a Cart: one of its Team's, or as a Spectator anyone's.</summary>
    public event Action<RobberyStarted>? RobberyStartedSeen;

    /// <summary>Raised when the local viewer hears that a batch of Goods was worth nothing: its own Side's, or as a Spectator anyone's.</summary>
    public event Action<BatchSpoiled>? BatchSpoiledSeen;

    /// <summary>Raised when the local viewer hears that one of its Robots goes flat before it can charge, or is flat; as a Spectator anyone's.</summary>
    public event Action<TickEvent>? BatteryNews;

    /// <summary>No way leads to one of a Side's Construction sites any more, and its Workers stopped.</summary>
    public event Action<SiteWayLost>? SiteWayLostSeen;

    /// <summary>Raised when a Final Call started or stopped or a Side was bought out, which everybody hears.</summary>
    public event Action<TickEvent>? BuyoutNews;

    /// <summary>Raised when a card begins to work on a building of the local viewer's Team, and when the sender of a Scheme was exposed, which everybody hears.</summary>
    public event Action<TickEvent>? CardNews;

    /// <summary>An auction began, or somebody won one.</summary>
    public event Action<TickEvent>? AuctionNews;

    /// <summary>Raised at the Call and at the Close of a Map event, which everybody hears.</summary>
    public event Action<TickEvent>? MapEventNews;

    /// <summary>Raised for what the local player hears of a neutral people.</summary>
    public event Action<PeopleTurned>? NeutralNews;

    /// <summary>Raised when a Side is about to win by Renown, or no longer.</summary>
    public event Action<RenownStretch>? RenownNews;

    /// <summary>Raised for news of a Glade: it is called, opened, blown open or answered.</summary>
    public event Action<TickEvent>? GladeNews;

    /// <summary>Raised when the local viewer sees Lightning strike, hears its bell or how a Storm went for its people, and when somebody breaks a Shelter open, which everybody hears.</summary>
    public event Action<TickEvent>? WeatherNews;

    /// <summary>Raised when a Watchtower of the viewer's Team, or as a Spectator anyone's, warns of enemies.</summary>
    public event Action<EnemySighted>? EnemySightedSeen;

    /// <summary>Raised when people of the viewer's Side walk out, go back to work, leave for good, or come to it from a rival.</summary>
    public event Action<TickEvent>? PeopleNews;

    /// <summary>Raised when the viewer's Side gets an offer, when one of its offers ends, and when a deal of its is over.</summary>
    public event Action<TickEvent>? OfferNews;

    /// <summary>Raised when every running effect has to go.</summary>
    public event Action? EffectsCleared;

    /// <summary>Drops every running effect, tracers and sounds, so nothing from before a seek plays on.</summary>
    public void ClearRunningEffects()
    {
        if (IsInsideTree())
        {
            CombatTracer.ClearAll(GetTree());
        }

        EffectsCleared?.Invoke();
        NexusClashAudio.From(this)?.StopAll();
    }

    /// <summary>
    /// Plays the events of the tick that just ran, filtered to what the local viewer saw, and
    /// returns them: the views draw deaths from them too.
    /// </summary>
    private List<TickEvent> PlayTickEvents(IReadOnlyList<TickEvent> events)
    {
        if (_simulation == null || events.Count == 0)
        {
            return [];
        }

        // Only what the local viewer saw during the tick plays: a hidden shooter's shot keeps
        // its target end, and an entity that left sight plays no destruction.
        LanSync?.CollectHostTickEvents(events);
        List<TickEvent> seen = [.. Observer.FilterEvents(events, _lastView, _simulation, LocalViewer)];
        PlayViewedEvents(seen);
        return seen;
    }

    /// <summary>
    /// Plays the events the local viewer saw, the same on a Host, a LAN Guest (from the Host's
    /// snapshot) and a Replay: the moments, then the defeats and the match's end.
    /// </summary>
    private void PlayViewedEvents(IEnumerable<TickEvent> seen)
    {
        List<SideDefeated> defeats = new();
        bool ended = false;
        foreach (TickEvent tickEvent in seen)
        {
            switch (tickEvent)
            {
                case SideDefeated defeated:
                    defeats.Add(defeated);
                    break;
                case NexusClash.Simulation.Matches.MatchEnded:
                    ended = true;
                    break;
                default:
                    if (!EffectsSuppressed)
                    {
                        PlayEvent(tickEvent);
                    }

                    break;
            }
        }

        PlayDefeats(defeats);
        if (ended)
        {
            PlayMatchEnded();
        }
    }

    /// <summary>
    /// Plays one moment the local viewer saw, the same on the Host and a Guest: shots and unseen
    /// shots, hits, a Hero's ability and what it blew up, an explosion, a Combat unit's stop note, stolen Goods, a spoiled batch, news of a Tier, a finished construction and the HQ alert. Destructions play as their views
    /// go; defeats and the end play on their own.
    /// </summary>
    private void PlayEvent(TickEvent tickEvent)
    {
        switch (tickEvent)
        {
            case ShotFired shot:
                CombatEffects.Play(this, shot);
                ShowBurst(shot.TargetPoint.ToGodot(), shot.BlastRadius);
                break;
            case UnseenShot unseen:
                CombatEffects.Play(unseen);
                ShowBurst(unseen.Position.ToGodot(), unseen.BlastRadius);
                break;
            case EntityDamaged damaged:
                if (_nodes.Entities.TryGetEntity(damaged.Target, out SideEntity? target))
                {
                    target.ShowHit(damaged.HpAfter, damaged.Amount);
                }

                break;
            case AbilityCast cast:
                AbilityCastSeen?.Invoke(cast);
                break;
            case AbilityBlast blast:
                AbilityBlastSeen?.Invoke(blast);
                break;
            case BuildingExploded exploded:
                ExplosionSeen?.Invoke(exploded);
                break;
            case AccumulatorBurst burst:
                AccumulatorBurstSeen?.Invoke(burst);
                break;
            case BuildingBurned burned:
                BurningSeen?.Invoke(burned);
                break;
            case RockBlownUp blast:
                RockBlastSeen?.Invoke(blast);
                ResearchNews?.Invoke(blast);
                break;
            case GoodsStolen stolen:
                GoodsStolenSeen?.Invoke(stolen);
                break;
            case RobberyStarted robbery:
                RobberyStartedSeen?.Invoke(robbery);
                break;
            case BatteryLow or RobotFlat or AirLow or OutOfAir or NetworkBurnedOut:
                BatteryNews?.Invoke(tickEvent);
                break;
            case SiteWayLost lost:
                SiteWayLostSeen?.Invoke(lost);
                break;
            case BatchSpoiled spoiled:
                BatchSpoiledSeen?.Invoke(spoiled);
                break;
            case FinalCallStarted or FinalCallStopped or SideBoughtOut:
                BuyoutNews?.Invoke(tickEvent);
                break;
            case CardStarted or SchemeExposed or ClosingInsured:
                CardNews?.Invoke(tickEvent);
                break;
            case AuctionOpened or AuctionClosed:
                AuctionNews?.Invoke(tickEvent);
                break;
            case TierUpgradeBegan or TierReached or TierTakenOver:
                TierNews?.Invoke(tickEvent);
                break;
            case TechnologyFinished or StudyBegan or StudiesLost or BreakthroughMade or HearsayGained or PitFellIn or GroundStruck or BorderCrossed or LevyCalled or LeverPulled or DriveInDanger or PostTaken or TestHeard or KnowledgeGained or EarNews or CartTaken or StatecraftNews:
                ResearchNews?.Invoke(tickEvent);
                break;
            case PeopleWalkedOut or WishGranted or PeopleLeft or PeopleJoined or UnitsSeized or UnitsGoOn:
                PeopleNews?.Invoke(tickEvent);
                break;
            case OfferMade or OfferEnded or DealEnded:
                OfferNews?.Invoke(tickEvent);
                break;
            case LightningStruck or BellRung or ShelterBroken or StormPassed or DepositCame or GroundCloses or GateMoved or PatienceSank or PatienceGiven or BuildingBuried or UnitsWashedAshore or IslandLeans or IslandWillFall or IslandFell:
                WeatherNews?.Invoke(tickEvent);
                break;
            case MapEventTurned:
                MapEventNews?.Invoke(tickEvent);
                break;
            case RenownStretch stretch:
                RenownNews?.Invoke(stretch);
                break;
            case PeopleTurned people:
                NeutralNews?.Invoke(people);
                break;
            case GladeCalled or GladeOpened or GladeBlasted or GladeAnswered or GladeGoodsBrought or GladeAsked or RelicRang or RelicStolen or ForbiddenNews:
                GladeNews?.Invoke(tickEvent);
                break;
            case EnemySighted sighted:
                EnemySightedSeen?.Invoke(sighted);
                break;
            case CombatStopped stopped:
                if (_nodes.Entities.TryGetUnit(stopped.Unit, out Unit? unit) && unit.Combat != null)
                {
                    NotifyCombatUnitStoppedWithNote(unit.Combat, CombatUnitLogic.FormatStop(stopped.Reason, unit.Combat.WeaponGood, unit.Combat.RearmBuildingName, Config?.Goods));
                }

                break;
            case ConstructionFinished finished:
                if (_nodes.Entities.TryGetBuilding(finished.Building, out Building? building))
                {
                    building.ShowConstructionFinished();
                }

                break;
            case Simulation.Matches.HqDamaged alert:
                HqDamaged?.Invoke(alert.Side, alert.Hq, alert.Amount);
                break;
        }
    }

    private void ShowBurst(Vector3 at, float radius)
    {
        if (radius > 0f)
        {
            ShotBurstSeen?.Invoke(at, radius);
        }
    }
}
