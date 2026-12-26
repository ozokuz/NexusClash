using System.Collections.Generic;
using NexusClash.Simulation.Combat;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Victory;

namespace NexusClash.Simulation.Net;

/// <summary>Writes and reads <see cref="TickEvent"/>s, a kind byte before each.</summary>
public static class TickEventCodec
{
    private enum Kind : byte
    {
        ShotFired = 1,
        EntityDamaged = 2,
        EntityDestroyed = 3,
        CombatStopped = 4,
        SideDefeated = 5,
        MatchEnded = 6,
        UnseenShot = 7,
        ConstructionFinished = 8,
        HqDamaged = 9,
        UnitProduced = 10,
        AbilityCast = 11,
        BuildingExploded = 12,
        AbilityBlast = 13,
        GoodsStolen = 14,
        FinalCallStarted = 15,
        FinalCallStopped = 16,
        SideBoughtOut = 17,
        BatchSpoiled = 18,
        CardStarted = 19,
        SchemeExposed = 20,
        AuctionOpened = 21,
        AuctionClosed = 22,
        ClosingInsured = 23,
        AccumulatorBurst = 50,
        RobberyStarted = 52,
        BatteryLow = 57,
        RobotFlat = 58,
        BuildingBurned = 59,
        TierUpgradeBegan = 70,
        TierReached = 71,
        TierTakenOver = 72,
        LightningStruck = 76,
        BellRung = 77,
        ShelterBroken = 78,
        StormPassed = 79,
        PeopleWalkedOut = 82,
        WishGranted = 83,
        PeopleLeft = 84,
        PeopleJoined = 85,
        UnitsSeized = 86,
        UnitsGoOn = 87,
        EnemySighted = 88,
        OfferMade = 92,
        OfferEnded = 93,
        DealEnded = 94,
        AirLow = 96,
        OutOfAir = 97,
        TechnologyFinished = 100,
        StudyBegan = 101,
        StudiesLost = 102,
        BreakthroughMade = 103,
        HearsayGained = 104,
        PitFellIn = 105,
        DriveInDanger = 106,
        PostTaken = 107,
        GroundStruck = 108,
        BorderCrossed = 109,
        LevyCalled = 110,
        TestHeard = 111,
        KnowledgeGained = 112,
        RockBlownUp = 114,
        LeverPulled = 115,
        NetworkBurnedOut = 98,
        MapEventTurned = 120,
        GladeOpened = 122,
        GladeAnswered = 123,
        GladeBlasted = 124,
        GladeCalled = 125,
        GladeGoodsBrought = 126,
        GladeAsked = 127,
        EarNews = 116,
        CartTaken = 117,
        StatecraftNews = 118,
        RelicRang = 131,
        RelicStolen = 132,
        ForbiddenNews = 133,
    }

    public static void WriteAll(PacketWriter writer, IReadOnlyCollection<TickEvent> events)
    {
        System.ArgumentNullException.ThrowIfNull(writer);
        System.ArgumentNullException.ThrowIfNull(events);
        writer.WriteCount(events.Count);
        foreach (TickEvent tickEvent in events)
        {
            Write(writer, tickEvent);
        }
    }

    public static List<TickEvent> ReadAll(PacketReader reader)
    {
        System.ArgumentNullException.ThrowIfNull(reader);
        int count = reader.ReadCount();
        List<TickEvent> events = new(count);
        for (int i = 0; i < count; i++)
        {
            events.Add(Read(reader));
        }

        return events;
    }

    public static void Write(PacketWriter writer, TickEvent tickEvent)
    {
        System.ArgumentNullException.ThrowIfNull(writer);
        System.ArgumentNullException.ThrowIfNull(tickEvent);
        writer.Write((byte)KindOf(tickEvent));
        writer.Write(tickEvent.Tick);
        writer.Write(tickEvent.Side);
        writer.Write(tickEvent.Position);
        switch (tickEvent)
        {
            case ShotFired shot:
                writer.Write(shot.Shooter);
                writer.Write(shot.Target);
                writer.Write(shot.TargetPoint);
                writer.Write((byte)shot.Result);
                writer.Write(shot.BlastRadius);
                break;
            case UnseenShot unseen:
                writer.Write(unseen.Target);
                writer.Write((byte)unseen.Result);
                writer.Write(unseen.BlastRadius);
                break;
            case EntityDamaged damaged:
                writer.Write(damaged.Target);
                writer.Write(damaged.Source);
                writer.Write(damaged.Amount);
                writer.Write(damaged.HpAfter);
                break;
            case EntityDestroyed destroyed:
                writer.Write(destroyed.Entity);
                break;
            case CombatStopped stopped:
                writer.Write(stopped.Unit);
                writer.Write((byte)stopped.Reason);
                break;
            case SideDefeated defeated:
                writer.Write(defeated.Placing);
                writer.Write((byte)defeated.Reason);
                break;
            case MatchEnded ended:
                MatchViewCodec.WriteOutcome(writer, ended.Outcome);
                break;
            case LightningStruck strike:
                writer.Write(strike.Target);
                writer.Write(strike.IsGrounded);
                break;
            case ShelterBroken broken:
                writer.Write(broken.Building);
                writer.Write(broken.By);
                break;
            case PeopleWalkedOut left:
                writer.Write(left.Count);
                writer.WriteOptional(left.Good);
                writer.Write(left.Amount);
                break;
            case WishGranted granted:
                writer.Write(granted.Count);
                break;
            case PeopleLeft gone:
                writer.Write(gone.Count);
                writer.Write(gone.Joined);
                break;
            case UnitsSeized seized:
                writer.Write(seized.Count);
                break;
            case UnitsGoOn go:
                writer.Write(go.Count);
                break;
            case PeopleJoined joined:
                writer.Write(joined.From);
                writer.Write(joined.Count);
                break;
            case OfferMade made:
                writer.Write(made.Offer);
                writer.Write(made.From);
                break;
            case OfferEnded ended:
                writer.Write(ended.Offer);
                writer.Write(ended.Other);
                writer.Write((byte)ended.End);
                break;
            case DealEnded over:
                writer.Write(over.Deal);
                writer.Write(over.Other);
                writer.Write((byte)over.End);
                writer.Write(over.By);
                break;
            case StormPassed passed:
                writer.Write(passed.Number);
                writer.Write(passed.Caught);
                writer.Write(passed.CouldHarm);
                break;
            case EnemySighted sighted:
                writer.Write(sighted.Watchtower);
                writer.Write(sighted.Count);
                writer.Write(sighted.Yaw);
                break;
            case TierUpgradeBegan began:
                writer.Write(began.Hq);
                writer.Write(began.Tier);
                writer.Write(began.EndsAt);
                break;
            case TechnologyFinished finished:
                writer.WriteOptional(finished.Technology);
                writer.Write((byte)finished.Branch);
                writer.Write(finished.Tier);
                writer.Write(finished.IsAnnounced);
                break;
            case StudyBegan study:
                writer.Write(study.Technology);
                break;
            case StudiesLost lost:
                writer.Write(lost.Count);
                break;
            case BreakthroughMade broken:
                writer.Write(broken.Technology);
                break;
            case HearsayGained heard:
                writer.Write(heard.Technology);
                writer.Write((byte)heard.From);
                break;
            case LevyCalled levy:
                writer.Write(levy.Count);
                break;
            case LeverPulled pulled:
                writer.Write(pulled.Engine);
                writer.Write((byte)pulled.Lever);
                break;
            case BorderCrossed crossed:
                writer.Write((byte)crossed.By);
                writer.Write(crossed.IsArmed);
                writer.Write(crossed.IsFirst);
                break;
            case GroundStruck struck:
                writer.Write(struck.Building);
                writer.Write(struck.Strike);
                writer.Write(struck.Within);
                break;
            case KnowledgeGained gained:
                writer.Write((byte)gained.Source);
                writer.Write(gained.Technology != null);
                if (gained.Technology is DefinitionId about)
                {
                    writer.Write(about);
                }

                writer.Write(gained.Amount);
                break;
            case TestHeard heard:
                writer.Write(heard.Range);
                writer.Write(heard.Good != null);
                if (heard.Good is DefinitionId tested)
                {
                    writer.Write(tested);
                }

                break;
            case PitFellIn fell:
                writer.Write(fell.Pit);
                writer.Write(fell.WentCold);
                break;
            case StatecraftNews news:
                writer.Write((byte)news.What);
                writer.Write(news.Other);
                writer.WriteOptional(news.About);
                break;
            case CartTaken taken:
                writer.Write(taken.Cart);
                writer.Write((byte)taken.By);
                break;
            case EarNews ear:
                writer.Write(ear.Building);
                writer.Write((byte)ear.What);
                break;
            case PostTaken taken:
                writer.Write(taken.Post);
                writer.Write((byte)taken.By);
                break;
            case DriveInDanger danger:
                writer.Write(danger.Building);
                writer.Write(danger.HasCracked);
                break;
            case TierReached reached:
                writer.Write(reached.Hq);
                writer.Write(reached.Tier);
                break;
            case TierTakenOver taken:
                writer.Write(taken.Hq);
                writer.Write(taken.Tier);
                break;
            case FinalCallStarted started:
                writer.Write(started.Buyer);
                writer.Write(started.EndsAt);
                break;
            case FinalCallStopped stop:
                writer.Write(stop.Buyer);
                break;
            case SideBoughtOut bought:
                writer.Write(bought.Buyer);
                break;
            case ConstructionFinished finished:
                writer.Write(finished.Building);
                break;
            case HqDamaged hq:
                writer.Write(hq.Hq);
                writer.Write(hq.Amount);
                break;
            case UnitProduced produced:
                writer.Write(produced.Factory);
                writer.Write(produced.Unit);
                break;
            case BuildingExploded exploded:
                writer.Write(exploded.Building);
                break;
            case BuildingBurned burned:
                writer.Write(burned.Building);
                writer.Write(burned.Radius);
                break;
            case BatteryLow low:
                writer.Write(low.Unit);
                writer.Write((byte)low.Trouble);
                break;
            case AirLow air:
                writer.Write(air.Unit);
                writer.Write((byte)air.Trouble);
                break;
            case OutOfAir empty:
                writer.Write(empty.Unit);
                break;
            case NetworkBurnedOut burnedOut:
                writer.Write(burnedOut.Building);
                break;
            case RobotFlat flat:
                writer.Write(flat.Unit);
                break;
            case AccumulatorBurst burst:
                writer.Write(burst.Building);
                writer.Write(burst.Radius);
                break;
            case RobberyStarted robbery:
                writer.Write(robbery.Target);
                break;
            case GoodsStolen stolen:
                writer.Write(stolen.From);
                writer.Write(stolen.Good);
                writer.Write(stolen.Amount);
                break;
            case BatchSpoiled spoiled:
                writer.Write(spoiled.Building);
                writer.Write(spoiled.Good);
                writer.Write(spoiled.Amount);
                break;
            case CardStarted card:
                writer.Write(card.Building);
                writer.Write(card.Card);
                break;
            case ClosingInsured insured:
                writer.Write(insured.Building);
                writer.Write(insured.Card);
                writer.Write(insured.Paid.Hundredths);
                break;
            case SchemeExposed exposed:
                writer.Write(exposed.Sender);
                writer.Write(exposed.Scheme);
                writer.Write(exposed.Paid.Hundredths);
                writer.Write(exposed.WasCaught);
                break;
            case AuctionOpened opened:
                writer.Write((byte)opened.Lot);
                writer.WriteOptional(opened.Patent);
                break;
            case AuctionClosed closed:
                writer.Write((byte)closed.Lot);
                writer.WriteOptional(closed.Patent);
                writer.Write(closed.Paid.Hundredths);
                writer.Write(closed.Share.Hundredths);
                break;
            case MapEventTurned turned:
                writer.Write(turned.Event);
                writer.Write(turned.IsOver);
                break;
            case GladeOpened glade:
                writer.Write(glade.Glade);
                writer.Write(glade.IsLoud);
                break;
            case GladeAnswered answer:
                writer.Write(answer.Glade);
                writer.Write(answer.Choice);
                writer.Write(answer.IsLoud);
                break;
            case GladeGoodsBrought brought:
                writer.Write(brought.Good);
                writer.Write(brought.Amount);
                break;
            case GladeCalled called:
                writer.Write(called.Glade);
                break;
            case RelicRang rang:
                writer.Write(rang.Relic);
                writer.Write(rang.Owner);
                break;
            case ForbiddenNews told:
                writer.Write((byte)told.Kind);
                writer.Write(told.Other);
                writer.WriteOptional(told.Thing);
                writer.Write(told.Amount);
                break;
            case RelicStolen stolen:
                writer.Write(stolen.Relic);
                writer.Write(stolen.By);
                break;
            case GladeAsked asked:
                writer.Write(asked.Glade);
                writer.Write(asked.Good);
                writer.Write(asked.Amount);
                writer.Write(asked.IsPaid);
                break;
            case AbilityBlast blast:
                writer.Write(blast.Caster);
                writer.Write(blast.From);
                writer.Write(blast.Radius);
                writer.Write(blast.IsKnownToTeam);
                break;
            case AbilityCast cast:
                writer.Write(cast.Caster);
                writer.Write(cast.Ability);
                writer.Write(cast.Point);
                writer.Write(cast.Target);
                writer.Write(cast.IsSecret);
                break;
        }
    }

    public static TickEvent Read(PacketReader reader)
    {
        System.ArgumentNullException.ThrowIfNull(reader);
        Kind kind = reader.ReadEnum<Kind>();
        long tick = reader.ReadInt64();
        SideId side = reader.ReadOwner();
        System.Numerics.Vector3 position = reader.ReadVector3();
        return kind switch
        {
            Kind.ShotFired => new ShotFired(tick, side, position, reader.ReadEntityId(), reader.ReadEntityId(), reader.ReadVector3(), reader.ReadEnum<ShotResult>(), reader.ReadSingle()),
            Kind.UnseenShot => new UnseenShot(tick, side, position, reader.ReadEntityId(), reader.ReadEnum<ShotResult>(), reader.ReadSingle()),
            Kind.EntityDamaged => new EntityDamaged(tick, side, position, reader.ReadEntityId(), reader.ReadEntityId(), reader.ReadInt32(), reader.ReadInt32()),
            Kind.EntityDestroyed => new EntityDestroyed(tick, side, position, reader.ReadEntityId()),
            Kind.CombatStopped => new CombatStopped(tick, side, position, reader.ReadEntityId(), reader.ReadEnum<CombatStop>()),
            Kind.SideDefeated => new SideDefeated(tick, side, position, reader.ReadInt32(), reader.ReadEnum<MatchEndReason>()),
            Kind.ConstructionFinished => new ConstructionFinished(tick, side, position, reader.ReadEntityId()),
            Kind.FinalCallStarted => new FinalCallStarted(tick, side, position, reader.ReadSide(), reader.ReadInt64()),
            Kind.FinalCallStopped => new FinalCallStopped(tick, side, position, reader.ReadSide()),
            Kind.SideBoughtOut => new SideBoughtOut(tick, side, position, reader.ReadSide()),
            Kind.LightningStruck => new LightningStruck(tick, side, position, reader.ReadEntityId(), reader.ReadBool()),
            Kind.BellRung => new BellRung(tick, side, position),
            Kind.ShelterBroken => new ShelterBroken(tick, side, position, reader.ReadEntityId(), reader.ReadSide()),
            Kind.PeopleWalkedOut => new PeopleWalkedOut(tick, side, position, reader.ReadInt32(), reader.ReadOptionalDefinitionId(), reader.ReadInt32()),
            Kind.WishGranted => new WishGranted(tick, side, position, reader.ReadInt32()),
            Kind.PeopleLeft => new PeopleLeft(tick, side, position, reader.ReadInt32(), reader.ReadInt32()),
            Kind.UnitsSeized => new UnitsSeized(tick, side, position, reader.ReadInt32()),
            Kind.UnitsGoOn => new UnitsGoOn(tick, side, position, reader.ReadInt32()),
            Kind.PeopleJoined => new PeopleJoined(tick, side, position, reader.ReadSide(), reader.ReadInt32()),
            Kind.OfferMade => new OfferMade(tick, side, position, reader.ReadEntityId(), reader.ReadOptionalSide()),
            Kind.OfferEnded => new OfferEnded(tick, side, position, reader.ReadEntityId(), reader.ReadSide(), reader.ReadEnum<Offers.OfferEnd>()),
            Kind.DealEnded => new DealEnded(tick, side, position, reader.ReadEntityId(), reader.ReadSide(), reader.ReadEnum<Offers.DealEnd>(), reader.ReadOptionalSide()),
            Kind.StormPassed => new StormPassed(tick, side, position, reader.ReadInt32(), reader.ReadInt32(), reader.ReadBool()),
            Kind.EnemySighted => new EnemySighted(tick, side, position, reader.ReadEntityId(), reader.ReadInt32(), reader.ReadSingle()),
            Kind.TierUpgradeBegan => new TierUpgradeBegan(tick, side, position, reader.ReadEntityId(), reader.ReadInt32(), reader.ReadInt64()),
            Kind.TechnologyFinished => new TechnologyFinished(tick, side, position, reader.ReadOptionalDefinitionId(), reader.ReadEnum<Definitions.ResearchBranch>(), reader.ReadInt32(), reader.ReadBool()),
            Kind.StudyBegan => new StudyBegan(tick, side, position, reader.ReadDefinitionId()),
            Kind.StudiesLost => new StudiesLost(tick, side, position, reader.ReadInt32()),
            Kind.BreakthroughMade => new BreakthroughMade(tick, side, position, reader.ReadDefinitionId()),
            Kind.HearsayGained => new HearsayGained(tick, side, position, reader.ReadDefinitionId(), reader.ReadEnum<SideId>()),
            Kind.LevyCalled => new LevyCalled(tick, side, position, reader.ReadInt32()),
            Kind.BorderCrossed => new BorderCrossed(tick, side, position, reader.ReadSide(), reader.ReadBool(), reader.ReadBool()),
            Kind.LeverPulled => new LeverPulled(tick, side, position, reader.ReadEntityId(), reader.ReadEnum<Weather.WeatherLever>()),
            Kind.GroundStruck => new GroundStruck(tick, side, position, reader.ReadEntityId(), reader.ReadInt32(), reader.ReadSingle()),
            Kind.KnowledgeGained => new KnowledgeGained(tick, side, position, reader.ReadEnum<KnowledgeSource>(), reader.ReadBool() ? reader.ReadDefinitionId() : null, reader.ReadInt32()),
            Kind.TestHeard => new TestHeard(tick, side, position, reader.ReadEntityId(), reader.ReadBool() ? reader.ReadDefinitionId() : null),
            Kind.RockBlownUp => new RockBlownUp(tick, side, position),
            Kind.PitFellIn => new PitFellIn(tick, side, position, reader.ReadEntityId(), reader.ReadBool()),
            Kind.StatecraftNews => new StatecraftNews(tick, side, position, reader.ReadEnum<StatecraftNewsKind>(), reader.ReadOptionalSide(), reader.ReadOptionalDefinitionId()),
            Kind.CartTaken => new CartTaken(tick, side, position, reader.ReadEntityId(), reader.ReadEnum<SideId>()),
            Kind.EarNews => new EarNews(tick, side, position, reader.ReadEntityId(), reader.ReadEnum<EarNewsKind>()),
            Kind.PostTaken => new PostTaken(tick, side, position, reader.ReadEntityId(), (SideId)reader.ReadByte()),
            Kind.DriveInDanger => new DriveInDanger(tick, side, position, reader.ReadEntityId(), reader.ReadBool()),
            Kind.TierReached => new TierReached(tick, side, position, reader.ReadEntityId(), reader.ReadInt32()),
            Kind.TierTakenOver => new TierTakenOver(tick, side, position, reader.ReadEntityId(), reader.ReadInt32()),
            Kind.HqDamaged => new HqDamaged(tick, side, position, reader.ReadEntityId(), reader.ReadInt32()),
            Kind.UnitProduced => new UnitProduced(tick, side, position, reader.ReadEntityId(), reader.ReadEntityId()),
            Kind.BuildingExploded => new BuildingExploded(tick, side, position, reader.ReadEntityId()),
            Kind.BuildingBurned => new BuildingBurned(tick, side, position, reader.ReadEntityId(), reader.ReadSingle()),
            Kind.BatteryLow => new BatteryLow(tick, side, position, reader.ReadEntityId(), reader.ReadEnum<Units.ChargeTrouble>()),
            Kind.AirLow => new AirLow(tick, side, position, reader.ReadEntityId(), reader.ReadEnum<Units.AirTrouble>()),
            Kind.OutOfAir => new OutOfAir(tick, side, position, reader.ReadEntityId()),
            Kind.NetworkBurnedOut => new NetworkBurnedOut(tick, side, position, reader.ReadEntityId()),
            Kind.RobotFlat => new RobotFlat(tick, side, position, reader.ReadEntityId()),
            Kind.AccumulatorBurst => new AccumulatorBurst(tick, side, position, reader.ReadEntityId(), reader.ReadSingle()),
            Kind.RobberyStarted => new RobberyStarted(tick, side, position, reader.ReadEntityId()),
            Kind.GoodsStolen => new GoodsStolen(tick, side, position, reader.ReadEntityId(), reader.ReadDefinitionId(), reader.ReadInt32()),
            Kind.BatchSpoiled => new BatchSpoiled(tick, side, position, reader.ReadEntityId(), reader.ReadDefinitionId(), reader.ReadInt32()),
            Kind.CardStarted => new CardStarted(tick, side, position, reader.ReadEntityId(), reader.ReadDefinitionId()),
            Kind.ClosingInsured => new ClosingInsured(tick, side, position, reader.ReadEntityId(), reader.ReadDefinitionId(), new Economy.Credits(reader.ReadInt64())),
            Kind.SchemeExposed => new SchemeExposed(tick, side, position, reader.ReadSide(), reader.ReadDefinitionId(), new Economy.Credits(reader.ReadInt64()), reader.ReadBool()),
            Kind.AuctionOpened => new AuctionOpened(tick, side, position, reader.ReadEnum<LotKind>(), reader.ReadOptionalDefinitionId()),
            Kind.AuctionClosed => new AuctionClosed(
                tick, side, position, reader.ReadEnum<LotKind>(), reader.ReadOptionalDefinitionId(), new Economy.Credits(reader.ReadInt64()), new Economy.Credits(reader.ReadInt64())),
            Kind.MapEventTurned => new MapEventTurned(tick, side, position, reader.ReadDefinitionId(), reader.ReadBool()),
            Kind.GladeOpened => new GladeOpened(tick, side, position, reader.ReadEntityId(), reader.ReadBool()),
            Kind.GladeAnswered => new GladeAnswered(tick, side, position, reader.ReadEntityId(), reader.ReadDefinitionId(), reader.ReadBool()),
            Kind.GladeAsked => new GladeAsked(tick, side, position, reader.ReadEntityId(), reader.ReadDefinitionId(), reader.ReadInt32(), reader.ReadBool()),
            Kind.RelicRang => new RelicRang(tick, side, position, reader.ReadDefinitionId(), reader.ReadSide()),
            Kind.RelicStolen => new RelicStolen(tick, side, position, reader.ReadDefinitionId(), reader.ReadSide()),
            Kind.ForbiddenNews => new ForbiddenNews(tick, side, position, (ForbiddenNewsKind)reader.ReadByte(), reader.ReadSide(), reader.ReadOptionalDefinitionId(), reader.ReadInt32()),
            Kind.GladeBlasted => new GladeBlasted(tick, side, position),
            Kind.GladeCalled => new GladeCalled(tick, side, position, reader.ReadEntityId()),
            Kind.GladeGoodsBrought => new GladeGoodsBrought(tick, side, position, reader.ReadDefinitionId(), reader.ReadInt32()),
            Kind.AbilityBlast => new AbilityBlast(tick, side, position, reader.ReadEntityId(), reader.ReadVector3(), reader.ReadSingle(), reader.ReadBool()),
            Kind.AbilityCast => new AbilityCast(
                tick, side, position, reader.ReadEntityId(), reader.ReadDefinitionId(), reader.ReadVector3(), reader.ReadEntityId(), reader.ReadBool()),
            _ => new MatchEnded(tick, side, position, MatchViewCodec.ReadOutcome(reader)),
        };
    }

    private static Kind KindOf(TickEvent tickEvent) => tickEvent switch
    {
        ShotFired => Kind.ShotFired,
        UnseenShot => Kind.UnseenShot,
        EntityDamaged => Kind.EntityDamaged,
        EntityDestroyed => Kind.EntityDestroyed,
        CombatStopped => Kind.CombatStopped,
        SideDefeated => Kind.SideDefeated,
        MatchEnded => Kind.MatchEnded,
        ConstructionFinished => Kind.ConstructionFinished,
        HqDamaged => Kind.HqDamaged,
        LightningStruck => Kind.LightningStruck,
        BellRung => Kind.BellRung,
        EnemySighted => Kind.EnemySighted,
        ShelterBroken => Kind.ShelterBroken,
        StormPassed => Kind.StormPassed,
        PeopleWalkedOut => Kind.PeopleWalkedOut,
        WishGranted => Kind.WishGranted,
        PeopleLeft => Kind.PeopleLeft,
        PeopleJoined => Kind.PeopleJoined,
        UnitsSeized => Kind.UnitsSeized,
        UnitsGoOn => Kind.UnitsGoOn,
        OfferMade => Kind.OfferMade,
        OfferEnded => Kind.OfferEnded,
        DealEnded => Kind.DealEnded,
        TierUpgradeBegan => Kind.TierUpgradeBegan,
        TechnologyFinished => Kind.TechnologyFinished,
        StudyBegan => Kind.StudyBegan,
        StudiesLost => Kind.StudiesLost,
        BreakthroughMade => Kind.BreakthroughMade,
        HearsayGained => Kind.HearsayGained,
        LevyCalled => Kind.LevyCalled,
        BorderCrossed => Kind.BorderCrossed,
        GroundStruck => Kind.GroundStruck,
        KnowledgeGained => Kind.KnowledgeGained,
        TestHeard => Kind.TestHeard,
        LeverPulled => Kind.LeverPulled,
        PitFellIn => Kind.PitFellIn,
        RockBlownUp => Kind.RockBlownUp,
        DriveInDanger => Kind.DriveInDanger,
        EarNews => Kind.EarNews,
        CartTaken => Kind.CartTaken,
        StatecraftNews => Kind.StatecraftNews,
        PostTaken => Kind.PostTaken,
        TierReached => Kind.TierReached,
        TierTakenOver => Kind.TierTakenOver,
        UnitProduced => Kind.UnitProduced,
        AbilityCast => Kind.AbilityCast,
        BuildingExploded => Kind.BuildingExploded,
        BuildingBurned => Kind.BuildingBurned,
        BatteryLow => Kind.BatteryLow,
        AirLow => Kind.AirLow,
        OutOfAir => Kind.OutOfAir,
        NetworkBurnedOut => Kind.NetworkBurnedOut,
        RobotFlat => Kind.RobotFlat,
        AccumulatorBurst => Kind.AccumulatorBurst,
        GoodsStolen => Kind.GoodsStolen,
        RobberyStarted => Kind.RobberyStarted,
        FinalCallStarted => Kind.FinalCallStarted,
        FinalCallStopped => Kind.FinalCallStopped,
        SideBoughtOut => Kind.SideBoughtOut,
        BatchSpoiled => Kind.BatchSpoiled,
        CardStarted => Kind.CardStarted,
        ClosingInsured => Kind.ClosingInsured,
        SchemeExposed => Kind.SchemeExposed,
        AuctionOpened => Kind.AuctionOpened,
        AuctionClosed => Kind.AuctionClosed,
        MapEventTurned => Kind.MapEventTurned,
        GladeOpened => Kind.GladeOpened,
        GladeAnswered => Kind.GladeAnswered,
        GladeBlasted => Kind.GladeBlasted,
        RelicRang => Kind.RelicRang,
        RelicStolen => Kind.RelicStolen,
        ForbiddenNews => Kind.ForbiddenNews,
        GladeAsked => Kind.GladeAsked,
        GladeCalled => Kind.GladeCalled,
        GladeGoodsBrought => Kind.GladeGoodsBrought,
        AbilityBlast => Kind.AbilityBlast,
        _ => throw new System.ArgumentException($"No wire form for {tickEvent.GetType().Name}.", nameof(tickEvent)),
    };
}
