using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Carts;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Movement;
using NexusClash.Simulation.Units;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// What a Storm does (<see cref="HazardRecord"/>): it harms who is in the open, turns a kind of road to mud, stops Carts and strikes what
/// stands tall and alone. Each part of a Hazard has its rule here, so a world with other Hazards needs data, and a new effect one more rule.
/// </summary>
public sealed partial class Match
{
    /// <summary>How often a Storm harms those in the open, in seconds.</summary>
    private const int HarmSeconds = 3;

    /// <summary>The mud on the roads now; null while they are dry.</summary>
    internal MudRecord? MudNow => _weather is { MudTicks: > 0 } ? MudOf(Environment.Storm!) : null;

    private static MudRecord? MudOf(StormRecord storm)
    {
        foreach (HazardRecord hazard in storm.Hazards)
        {
            if (hazard.Mud != null)
            {
                return hazard.Mud;
            }
        }

        return null;
    }

    private int MudTicksOf(WeatherState weather) =>
        MudOf(StormNow) is MudRecord mud ? weather.TicksLeft + (mud.DrySeconds * TickRate.TicksPerSecond) : 0;

    /// <summary>True for a Cart that has to stand still: one that isn't under cover from all of a Storm that is on, or is stuck on a Track (<see cref="IsBogged"/>).</summary>
    internal bool WaitsOutStorm(CartState cart) => IsBogged(cart) || (IsStormOn && !IsSafeFromStorm(cart.Position, cart.Side, forCart: true));

    /// <summary>True for a Cart that goes nowhere now: it waits out a Storm, or its ground is closed or it is buried.</summary>
    private bool StandsStill(CartState cart) => IsGroundClosed(cart.Position) || IsBuriedAt(cart.Position) || WaitsOutStorm(cart);

    private void TickHazards(WeatherState weather)
    {
        if (weather.Phase != WeatherPhase.Storm)
        {
            _sentOut.Clear();
            return;
        }

        int elapsed = TicksOf(WeatherPhase.Storm) - weather.TicksLeft;
        const int step = HarmSeconds * TickRate.TicksPerSecond;
        if (elapsed > 0 && elapsed % step == 0)
        {
            HarmThoseOutside(weather, elapsed / step);
            ShakeEdges(elapsed / step);
        }

        TickSurges(elapsed);
        if (StrikesOf(StormNow) is StrikesRecord strikes)
        {
            int due = StrikesDue(weather);
            while (weather.Strikes < due)
            {
                Strike(strikes, weather.Strikes++);
            }
        }
    }

    /// <summary>What <paramref name="step"/> number so many takes off everyone a Storm finds in the open: whole HP, so that a full Storm adds up to what the Hazards say.</summary>
    private void HarmThoseOutside(WeatherState weather, int step)
    {
        foreach (UnitState unit in new List<UnitState>(_units))
        {
            if (unit.Side == SideId.Neutral || !unit.IsAlive || !MindsStorm(unit) || HarmPerMinuteAt(unit) is not (> 0 and long perMinute))
            {
                continue;
            }

            SideWeather side = weather.Sides[(int)unit.Side];
            if (!side.Caught.Contains(unit.Id) && !_sentOut.Contains(unit.Id))
            {
                side.Caught.Add(unit.Id);
                Hurt(unit, HurtCause.Storm);
            }

            long HarmBy(int steps) => unit.MaxHp * perMinute * steps * HarmSeconds / (100L * 100L * 60L);
            int harm = (int)(HarmBy(step) - HarmBy(step - 1));
            if (harm > 0)
            {
                DealDamage(unit.Id, harm, EntityId.None);
            }
        }
    }

    /// <summary>What <paramref name="step"/> number so many takes off every building too near the edge of the Map. An HQ stands through it, and so does a Construction site.</summary>
    private void ShakeEdges(int step)
    {
        if (StormNow.Hazards.FirstOrDefault(hazard => hazard.Edge != null)?.Edge is not EdgeHarmRecord edge)
        {
            return;
        }

        foreach (BuildingState building in new List<BuildingState>(_buildings))
        {
            if (building.Side == SideId.Neutral || !building.IsAlive || building.IsUnderConstruction || IsHq(building) || !IsNearEdge(building.Position, edge.Reach))
            {
                continue;
            }

            long perMinute = (long)edge.HarmPerMinute * StormStrengthAt(building.Position);
            long HarmBy(int steps) => building.MaxHp * perMinute * steps * HarmSeconds / (100L * 100L * 60L);
            int harm = (int)(HarmBy(step) - HarmBy(step - 1));
            if (harm > 0)
            {
                DealDamage(building.Id, harm, EntityId.None);
            }
        }
    }

    /// <summary>True for a place where some Storm of this world shakes buildings down.</summary>
    internal bool IsOnShakyEdge(Vector3 position) => _weather != null && Environment.Storm!.Hazards.Any(hazard => hazard.Edge is EdgeHarmRecord edge && IsNearEdge(position, edge.Reach));

    private bool IsNearEdge(Vector3 position, float reach)
    {
        Vector2 inner = ((Map?.Size ?? Settings.MapSize) * 0.5f) - new Vector2(reach);
        return SimMath.Abs(position.X) > inner.X || SimMath.Abs(position.Z) > inner.Y;
    }

    /// <summary>What a minute where it is takes off <paramref name="unit"/> now, in hundredths of a percent: of every Hazard that nothing covers it from.</summary>
    private long HarmPerMinuteAt(UnitState unit)
    {
        if ((_burdens.Count > 0 && IsWarmedByStar(unit)) || IsStormTurned(unit.Position) || IsDryAtEvent(unit))
        {
            return 0;
        }

        long harm = 0;
        bool mindsRain = MindsRain(unit);
        bool isLiving = IsLiving(unit);
        int strength = StormStrengthAt(unit.Position);
        foreach (HazardRecord hazard in StormNow.Hazards)
        {
            int each = hazard.HarmPerMinute + (mindsRain ? hazard.WetHarmPerMinute : 0) + (isLiving ? hazard.LivingHarmPerMinute : 0);
            harm += each > 0 && HasBegun(hazard) && !IsCovered(hazard.CoveredBy, unit.Position, unit.Side) ? (long)each * strength : 0;
        }

        return harm;
    }

    /// <summary>True once <paramref name="hazard"/> does something to people in the Storm that is on.</summary>
    private bool HasBegun(HazardRecord hazard) => StormTicksSoFar * 100L >= (long)TicksOf(WeatherPhase.Storm) * hazard.FromPercent;

    /// <summary>True for somebody who breathes: who carries air or feels the cold where the world asks for that, and elsewhere whose people would.</summary>
    private bool IsLiving(UnitState unit) => unit.Air != null || FeelsCold(unit.Side)
        || (Environment.Air == null && Environment.Warmth == null && unit.Side != SideId.Neutral && FactionOf(unit.Side).Breathes);

    /// <summary>How fast <paramref name="unit"/> walks in what is in the air now, as a share of its pace: under cover nobody is slowed.</summary>
    internal float StormPaceOf(UnitState unit)
    {
        if (!IsStormOn)
        {
            return 1f;
        }

        int percent = 100;
        foreach (HazardRecord hazard in StormNow.Hazards)
        {
            if (hazard.LivingWalkPercent < percent && HasBegun(hazard) && IsLiving(unit) && !IsCovered(hazard.CoveredBy, unit.Position, unit.Side) && !IsStormTurned(unit.Position))
            {
                percent = hazard.LivingWalkPercent;
            }
        }

        return percent / 100f;
    }

    /// <summary>True when the Storm of now harms the people of <paramref name="side"/> who are in the open. One that doesn't says nothing about whether they had a place.</summary>
    internal bool CanStormHarm(SideId side) => CanHarm(StormNow, side);

    /// <summary>True when some Storm of this world can harm them. Where none can, nobody of the Side ever learns to get inside, so no Tier asks for it.</summary>
    private bool CanAnyStormHarm(SideId side) => _weather != null && CanHarm(Environment.Storm!, side);

    /// <summary>True when no Storm of this world does anything to anybody, and nothing falls in one. There is no bell then, as nobody has a reason to go inside.</summary>
    internal bool AreStormsHarmless => Environment.ComingDeposits == null && Environment.Storm?.Hazards.All(hazard => hazard.IsHarmless) == true;

    private bool CanHarm(StormRecord storm, SideId side)
    {
        FactionRecord faction = FactionOf(side);
        foreach (HazardRecord hazard in storm.Hazards)
        {
            if (hazard.HarmPerMinute > 0 || (hazard.WetHarmPerMinute > 0 && faction.NeedFor(NeedKind.DryPlace) != null) || (hazard.LivingHarmPerMinute > 0 && (faction.Breathes || faction.NeedFor(NeedKind.Warmth) != null)))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>True for whoever can go inside, and so should: not a Hero that stands as a wall, nor one that has seized, in which nothing runs that rain could stop.</summary>
    private static bool MindsStorm(UnitState unit) => unit.Hero is not { IsWall: true } && !unit.HasSeized;

    /// <summary>True for one of those who want a dry place: rain harms it more, and stops it for a while.</summary>
    private bool MindsRain(UnitState unit) => unit.Side != SideId.Neutral && FactionOf(unit.Side).NeedFor(NeedKind.DryPlace) != null;

    /// <summary>True while the rain has <paramref name="unit"/> standing still: a few seconds at a time in the open, not everybody at once. Under cover it goes on.</summary>
    internal bool IsShorted(UnitState unit)
    {
        if (!IsStormOn || !unit.Inside.IsNone || !MindsRain(unit) || !MindsStorm(unit) || (_burdens.Count > 0 && IsWarmedByStar(unit)) || IsStormTurned(unit.Position) || IsDryAtEvent(unit))
        {
            return false;
        }

        foreach (HazardRecord hazard in StormNow.Hazards)
        {
            if (hazard.ShortEverySeconds > 0 && (_tick + (unit.Id.Value * 37L)) % TicksIn(hazard.ShortEverySeconds) < TicksIn(hazard.ShortSeconds)
                && !IsCovered(hazard.CoveredBy, unit.Position, unit.Side))
            {
                return true;
            }
        }

        return false;
    }

    private static StrikesRecord? StrikesOf(StormRecord storm) => StrikingHazardOf(storm)?.Strikes;

    private static HazardRecord? StrikingHazardOf(StormRecord storm)
    {
        foreach (HazardRecord hazard in storm.Hazards)
        {
            if (hazard.Strikes != null)
            {
                return hazard;
            }
        }

        return null;
    }

    /// <summary>How many strikes of the Storm that is on have come down by now.</summary>
    private int StrikesDue(WeatherState weather) =>
        weather.Phase == WeatherPhase.Storm && StrikesOf(StormNow) is StrikesRecord strikes
            ? (int)(TickRate.SecondsOf(TicksOf(WeatherPhase.Storm) - weather.TicksLeft) / strikes.EverySeconds)
            : 0;

    /// <summary>What strike number <paramref name="index"/> of the coming Storm would hit as things stand, and where; no target when nothing stands tall near where it comes down.</summary>
    internal (EntityId Target, Vector3 Place) StrikeTarget(int index)
    {
        Vector3 down = ComingStorm.StrikeAt(index);
        if (IsStormTurned(down))
        {
            return (EntityId.None, down with { Y = GroundHeightAt(down) });
        }

        if (StrikesOf(StormNow) is not StrikesRecord strikes)
        {
            return (EntityId.None, down);
        }

        // One with room takes it. A full one still draws it, and it hits what else stands there.
        if (CatcherDrawing(down) is BuildingState catcher)
        {
            if (HasRoomToCatch(catcher))
            {
                return (catcher.Id, catcher.Position);
            }

            down = catcher.Position;
        }

        List<Tall> near = TallThingsNear(down, strikes.Reach);
        near.Sort((a, b) => a.IsMetal != b.IsMetal ? b.IsMetal.CompareTo(a.IsMetal)
            : a.Height != b.Height ? b.Height.CompareTo(a.Height)
            : a.Distance != b.Distance ? a.Distance.CompareTo(b.Distance)
            : a.Id.CompareTo(b.Id));
        if (near.Count == 0)
        {
            return (EntityId.None, down with { Y = GroundHeightAt(down) });
        }

        // Something taller beside it takes the strike in its place, also from out of reach.
        Tall hit = near[0];
        foreach (Tall other in TallThingsNear(hit.Place, strikes.LoneRadius))
        {
            hit = other.Height > hit.Height ? other : hit;
        }

        return (hit.Id, hit.Place);
    }

    /// <summary>Something that reaches up: a building with an <see cref="ExposureRecord"/>, or a Deposit of a Good with a height.</summary>
    private readonly record struct Tall(EntityId Id, Vector3 Place, float Height, bool IsMetal, float Distance);

    /// <summary>What a strike could hit there. A building under cover isn't among it, unless it is there to be hit, nor a Deposit under a roof; a young one isn't tall yet.</summary>
    private List<Tall> TallThingsNear(Vector3 place, float radius)
    {
        // The distance first: every view of an Omen looks through all of them, and few are near.
        List<Tall> found = [];
        List<BuildingState>? roofs = null;
        DefinitionId? coveredBy = StrikingHazardOf(StormNow)?.CoveredBy;
        foreach (BuildingState building in _buildings)
        {
            if (!building.IsSolid && GivesCoverByWork(building))
            {
                (roofs ??= []).Add(building);
            }

            float distance = UnitMover.FlatDistance(building.Position, place);
            if (distance <= radius && building.IsAlive && !building.IsUnderConstruction && Definitions.GetBuilding(building.Definition).Exposure is ExposureRecord exposure
                && !(IsCatcher(building.Id) && !HasRoomToCatch(building))
                && (exposure.IsGrounded || (!IsCovered(coveredBy, building) && !IsInShelteredTown(building.Position, building.Side))) && !IsStormTurned(building.Position))
            {
                found.Add(new Tall(building.Id, building.Position, exposure.Height, exposure.IsMetal, distance));
            }
        }

        foreach (DepositState deposit in _deposits.Near(place, radius))
        {
            float distance = UnitMover.FlatDistance(deposit.Position, place);
            if (distance <= radius && IsTall(deposit, out float height) && !IsUnderRoof(deposit, roofs))
            {
                found.Add(new Tall(deposit.Id, deposit.Position, height, IsMetal: false, distance));
            }
        }

        return found;
    }

    private void Strike(StrikesRecord strikes, int index)
    {
        (EntityId target, Vector3 place) = StrikeTarget(index);
        SideId side = SideId.Neutral;
        bool isGrounded = false;
        if (_buildingsById.TryGetValue(target, out BuildingState? building))
        {
            side = building.Side;
            isGrounded = Definitions.GetBuilding(building.Definition).Exposure is { IsGrounded: true };
        }

        _tickEvents.Add(new LightningStruck(_tick, side, place, target, isGrounded));
        if (!isGrounded && CatcherDrawing(place) == null)
        {
            // What a catcher draws, full or not, leaves nothing to study: nobody gets samples at its own door that way.
            AddStrangePlace(StrangePlaceKind.LightningScar, place);
        }

        if (building != null && HasRoomToCatch(building))
        {
            Catch(building, CatcherOf(building)!.PerStrike * StormStrengthAt(place) / 100);
        }
        else if (building != null && !isGrounded)
        {
            HarmByStorm(building, (int)((long)building.MaxHp * strikes.BuildingHarm * StormStrengthAt(place) / 10_000L));
            if (building.IsAlive)
            {
                building.Conditions.Break();
            }
        }
        else if (_deposits.TryGet(target, out DepositState? deposit))
        {
            if (HasFills)
            {
                LightFire(strikes, deposit);
            }
            else
            {
                Burn(strikes, deposit);
            }
        }
    }

    /// <summary>Burns a part of <paramref name="struck"/>, and of each tall Deposit the fire goes over to from one that burns.</summary>
    private void Burn(StrikesRecord strikes, DepositState struck)
    {
        List<BuildingState> roofs = RoofsAtWork();
        List<DepositState> burning = [struck];
        HashSet<EntityId> caught = [struck.Id];
        for (int i = 0; i < burning.Count; i++)
        {
            foreach (DepositState next in _deposits.Near(burning[i].Position, strikes.FireReach))
            {
                if (!caught.Contains(next.Id) && IsTall(next, out _) && UnitMover.FlatDistance(next.Position, burning[i].Position) <= strikes.FireReach && !IsUnderRoof(next, roofs) && EventRandom.Next(0, 100) < strikes.FirePercent)
                {
                    burning.Add(next);
                    caught.Add(next.Id);
                }
            }
        }

        foreach (DepositState deposit in burning)
        {
            Extract(deposit, (int)((long)deposit.MaxYield * strikes.DepositHarm * StormStrengthAt(deposit.Position) / 10_000L));
        }
    }

    /// <summary>The roofs that hold. Fire keeps off what they keep the strikes off, too.</summary>
    private List<BuildingState> RoofsAtWork() => _buildings.FindAll(building => !building.IsSolid && GivesCoverByWork(building));

    private static bool IsUnderRoof(DepositState deposit, List<BuildingState>? roofs) =>
        roofs?.Exists(roof => PlacementPreview.FootprintsOverlap(deposit.Position, 0f, 0f, roof.Position, roof.Footprint)) == true;

    /// <summary>True for a grown Deposit that reaches up, which a strike or a fire finds.</summary>
    private bool IsTall(DepositState deposit, out float height)
    {
        height = Definitions.DepositHeightOf(deposit.Good, deposit.Fill);
        return height > 0f && !deposit.IsDepleted && !deposit.IsYoung;
    }
}
