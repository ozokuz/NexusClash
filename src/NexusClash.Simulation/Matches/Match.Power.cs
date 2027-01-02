using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Power;
using NexusClash.Simulation.Production;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Power, in a Match mode that has it (<see cref="PowerRecord"/>). Before the buildings of a Side work, each island of its network adds up what
/// it makes and stores and shares that out among what is at work: the most urgent circuit first, and everybody on one that is short alike. All
/// sums are whole numbers. What a building gets then sets how fast it works (<see cref="WorkSpeedOf"/>).
/// </summary>
public sealed partial class Match
{
    private static readonly PowerUseRecord _usesNoPower = new();
    private readonly Dictionary<SideId, PowerNetwork> _powerNetworks = [];

    /// <summary>How often a network was worked out so far, for tests and measuring.</summary>
    internal int PowerNetworksBuilt { get; private set; }

    /// <summary>The network of <paramref name="side"/> as it hangs now. It is worked out again only when a building came or went, a Pylon began or stopped to work, or a Relic that makes power was moved.</summary>
    internal PowerNetwork PowerNetworkOf(SideId side)
    {
        if (!_powerNetworks.TryGetValue(side, out PowerNetwork? network) || !network.IsCurrent || network.Relic != PowerRelicOf(side))
        {
            network = new PowerNetwork(_buildings.Where(building => building.Side == side && building.IsAlive), Definitions, PowerUseOf, MakesPower, PowerRelicOf(side));
            _powerNetworks[side] = network;
            PowerNetworksBuilt++;
        }

        return network;
    }

    private void TickPower(SideId side)
    {
        if (Mode.Power == null)
        {
            return;
        }

        _profiler?.BeginSection(Profiling.SimulationProfileSection.Power);
        try
        {
            PowerNetwork network = PowerNetworkOf(side);
            bool isOff = IsSwitchedOff(side);
            PowerGuardians(side, island: null, hasPower: false);
            foreach (PowerIsland island in network.Islands)
            {
                int driven = island.Drive == null ? 0 : DrivePercentOf(island.Drive);
                foreach (BuildingState user in island.Users)
                {
                    user.KnowHow.DrivenPercent = driven;
                }

                if (isOff && island.Drive == null)
                {
                    foreach (BuildingState user in island.Users)
                    {
                        user.Power.Share = 0;
                    }

                    PowerGuardians(side, island, hasPower: false);
                    continue;
                }

                PowerBalance balance = BalanceOf(island);
                foreach (BuildingState user in island.Users)
                {
                    user.Power.Share = balance.ShareOf(user.Power.Circuit);
                }

                PowerGuardians(side, island, balance.Shares.Vital >= PowerState.Full);
                Store(island, balance.Made - balance.Used);
            }

            foreach (BuildingState user in network.CutOff)
            {
                user.Power.Share = 0;
                user.KnowHow.DrivenPercent = 0;
            }
        }
        finally
        {
            _profiler?.EndSection(Profiling.SimulationProfileSection.Power);
        }
    }

    /// <summary>What <paramref name="island"/> has and wants now.</summary>
    internal PowerBalance BalanceOf(PowerIsland island)
    {
        long made = 0;
        foreach ((BuildingState maker, int makes) in island.Makers)
        {
            made += MakesPower(maker) ? makes : 0;
        }

        made += island.FromRelic;
        long stored = 0;
        long room = 0;
        foreach ((BuildingState store, int holds) in island.Stores)
        {
            // One that is being built or taken apart gives nothing and takes nothing.
            stored += store.IsOperational ? store.Power.Charge : 0;
            room += store.IsOperational ? RoomOf(store, holds) : 0;
        }

        long vital = GuardianPowerOn(island);
        long work = 0;
        long rest = 0;
        foreach (BuildingState user in island.Users)
        {
            int wanted = PowerWantedBy(user);
            vital += user.Power.Circuit == PowerCircuit.Vital ? wanted : 0;
            work += user.Power.Circuit == PowerCircuit.Work ? wanted : 0;
            rest += user.Power.Circuit == PowerCircuit.Rest ? wanted : 0;
        }

        // A drive gives whatever it drives all it wants.
        long all = vital + work + rest;
        return island.Drive != null
            ? new PowerBalance(all, all, all, 0, 0, new PowerShares(PowerState.Full, PowerState.Full, PowerState.Full))
            : PowerBalance.Of(made, stored, room, vital, work, rest);
    }

    /// <summary><see cref="BalanceOf"/> as views show it: worked out once a tick.</summary>
    internal PowerBalance ShownBalanceOf(PowerIsland island)
    {
        if (island.Shown is not { } shown || shown.At != _tick)
        {
            island.Shown = shown = (_tick, BalanceOf(island));
        }

        return shown.Balance;
    }

    /// <summary>What all islands of <paramref name="side"/> have and want together.</summary>
    internal PowerBalance PowerOf(SideId side)
    {
        PowerBalance all = default;
        foreach (PowerIsland island in PowerNetworkOf(side).Islands)
        {
            PowerBalance one = ShownBalanceOf(island);
            all = new PowerBalance(all.Made + one.Made, all.Wanted + one.Wanted, all.Used + one.Used, all.Stored + one.Stored, all.Room + one.Room, default);
        }

        return all;
    }

    /// <summary>Puts <paramref name="surplus"/> into the Accumulators of <paramref name="island"/>, or takes what is missing out of them, in even parts as far as they can.</summary>
    private void Store(PowerIsland island, long surplus)
    {
        long left = SimMath.Abs((int)SimMath.Clamp(surplus, -int.MaxValue, int.MaxValue));
        while (left > 0)
        {
            int able = 0;
            foreach ((BuildingState store, int holds) in island.Stores)
            {
                able += AbleTo(store, holds) > 0 ? 1 : 0;
            }

            if (able == 0)
            {
                return;
            }

            long part = SimMath.Max(1, left / able);
            foreach ((BuildingState store, int holds) in island.Stores)
            {
                int moved = (int)SimMath.Min(SimMath.Min(part, left), AbleTo(store, holds));
                store.Power.Charge += surplus > 0 ? moved : -moved;
                left -= moved;
            }
        }

        int AbleTo(BuildingState store, int holds) => !store.IsOperational ? 0 : surplus > 0 ? RoomOf(store, holds) - store.Power.Charge : store.Power.Charge;
    }

    /// <summary>True while <paramref name="maker"/> makes power: a Generator only while its fire burns, an HQ also while it is closed for a new Tier, a drive unless it is locked.</summary>
    internal bool MakesPower(BuildingState maker) => maker.IsStanding && !maker.KnowHow.IsLocked && (!IsGenerator(maker) || maker.Power.IsLit);

    private bool IsGenerator(BuildingState building) => Mode.Power != null && Definitions.IsGenerator(building.Definition);

    /// <summary>What <paramref name="building"/> uses while it has work, and the circuit it starts on; an amount of 0 when power does nothing for it.</summary>
    internal PowerUseRecord PowerUseOf(BuildingState building) => building.Power.Use ??= FindPowerUse(building);

    private PowerUseRecord FindPowerUse(BuildingState building)
    {
        BuildingRecord record = Definitions.GetBuilding(building.Definition);
        if (Mode.Power is not PowerRecord power || building.Side == SideId.Neutral || record.IsHq || record.Ruin != null || record.Power is { Makes: > 0 })
        {
            return _usesNoPower;
        }

        if (record.Power?.Uses is PowerUseRecord own)
        {
            return own;
        }

        PowerUseRecord use = building.Turret != null ? power.Turrets
            : record.HasMachines || (record.IsForLearning && record.Archive == null && CrewOf(building) == null) || GreatNow(building) != null ? power.Machines
            : _usesNoPower;
        if (ActiveRecipeOf(building) is { NeedsPower: true } && use.Amount == 0)
        {
            use = power.Machines;
        }

        return CrewOf(building) == null && !NeedsPower(building) ? _usesNoPower : use with { Amount = use.Amount * PowerTimesOf(building) };
    }

    /// <summary>True when <paramref name="building"/> stands still without power: nobody works there and its Faction needs it then, its recipe does, or it is a Bigger one.</summary>
    internal bool NeedsPower(BuildingState building) =>
        (FactionOf(building.Side).Power is { StandsStillWithout: true } && CrewOf(building) == null) || HasMachinesOnPower(building)
        || Definitions.GetBuilding(building.Definition) is { IsForCover: true, Power.Uses: not null };

    /// <summary>
    /// The power <paramref name="building"/> wants now: nothing while it has no work, or a whole crew does it. A building that takes power for
    /// something else, such as what it charges, says here how much; what it gets of it is its <see cref="PowerState.Share"/>.
    /// </summary>
    internal int PowerWantedBy(BuildingState building)
    {
        int amount = PowerUseOf(building).Amount;
        if (amount == 0 || building.KnowHow.RestsForPartner || !building.KnowHow.FaultAt.IsNone || !IsOpen(building) || building.Conditions.WorkFactor <= 0f || !IsAtWork(building))
        {
            return 0;
        }

        if (IsCharger(building))
        {
            // For each pad somebody stands on.
            return amount * CountChargingAt(building).Charging * RationsOf(building.Side).UsePerMille / 1000;
        }

        if (CrewOf(building) is not CrewRecord crew)
        {
            return amount;
        }

        float hands = CrewSpeedOf(building);
        return hands > 0f && (hands < FullSpeedOf(building, crew) || NeedsPower(building)) ? amount : 0;
    }

    /// <summary>True when <paramref name="building"/> would do something if it had power and people.</summary>
    private bool IsAtWork(BuildingState building) => building switch
    {
        { AutomaticFactory: AutomaticFactoryState cycle } => cycle is { IsPaused: false, IsSwitching: false } && (cycle.IsProducing || IsReady(cycle.Block)) && ActiveRecipeOf(building) != null,
        { ProductionBuilding: ProductionBuildingState queue } => !queue.IsPaused && (queue.HasActiveBuild || (queue.Waiting.Count > 0 && IsReady(queue.Block))),
        _ => !IsLearningBuilding(building) || IsLearningAt(building),
    };

    private static bool IsReady(ProductionBlock block) => block is ProductionBlock.None or ProductionBlock.NoPower;

    /// <summary>True for a building that power would help and that gets none: it stands near no working Pylon, or its circuit is off.</summary>
    internal bool IsCutOff(BuildingState building) => PowerUseOf(building).Amount > 0 && building.Power.Share == 0;

    /// <summary>True when <paramref name="building"/> does nothing because it has no power.</summary>
    internal bool StandsWithoutPower(BuildingState building) => Mode.Power != null && IsCutOff(building) && NeedsPower(building);

    /// <summary>How fast <paramref name="building"/> goes with its power, when it goes at <paramref name="hands"/> with its crew alone.</summary>
    private float WithPower(BuildingState building, float hands)
    {
        if (Mode.Power is not PowerRecord power || PowerUseOf(building).Amount == 0)
        {
            return hands;
        }

        float share = building.Power.Share / (float)PowerState.Full;
        return GreatNow(building) != null ? hands * share
            : CrewOf(building) is CrewRecord crew
            ? NeedsPower(building) ? SimMath.Max(hands, SimMath.Min(FullSpeedOf(building, crew), hands * power.HandsPerWorker)) * share
            : SimMath.Max(hands, SimMath.Min(FullSpeedOf(building, crew), hands * (1f + ((power.HandsPerWorker - 1f) * share))))
            : NeedsPower(building) ? hands * share
            : hands;
    }

    /// <summary>How fast <paramref name="building"/> goes with every place taken by the best there is.</summary>
    private float FullSpeedOf(BuildingState building, CrewRecord crew)
    {
        float best = 0f;
        foreach (CrewMemberRecord member in crew.Members)
        {
            best = SimMath.Max(best, member.Speed);
        }

        // Twice the crew at half the speed each comes to the same.
        return crew.EmptySpeed + (best * (GreatNow(building)?.Places ?? Definitions.GetBuilding(building.Definition).Places));
    }

    /// <summary>Puts a new building on the circuit the Match mode names for it.</summary>
    private void OpenPower(BuildingState building)
    {
        if (Mode.Power != null)
        {
            building.Power.Circuit = PowerUseOf(building).Circuit;
        }
    }

    /// <summary>
    /// Where <paramref name="side"/>'s Team sees smoke rise out of the Fog: over running Generators and Charcoal clamps of others, on ground it has explored and
    /// doesn't see now. A place is the middle of a square of <see cref="PowerRecord.SmokeCells"/> cells, each once and by place, so that it tells
    /// neither what stands there exactly, nor how many or whose.
    /// </summary>
    internal ValueList<System.Numerics.Vector3> SmokeSeenBy(SideId side)
    {
        if (Mode.Power is not PowerRecord power || !Fog.Enabled)
        {
            return [];
        }

        SortedSet<(int X, int Z)> squares = [];
        foreach (BuildingState building in _buildings)
        {
            if (building.IsAlive && SmokesFar(building) && !AreAllies(building.Side, side) && !Fog.IsVisibleTo(side, building.Id)
                && Fog.CellAt(side, building.Position) == VisibilityState.Explored && BuildGrid.TryCellAt(building.Position, out int x, out int z))
            {
                squares.Add((x / power.SmokeCells, z / power.SmokeCells));
            }
        }

        return [.. squares.Select(square => BuildGrid.CellCenter((square.X * power.SmokeCells) + (power.SmokeCells / 2), (square.Z * power.SmokeCells) + (power.SmokeCells / 2)))];
    }

    /// <summary>True while its smoke shows over the Fog.</summary>
    internal bool SmokesFar(BuildingState building) =>
        building.Power.IsLit || (building.AutomaticFactory is { IsProducing: true } && ActiveRecipeOf(building) is { SmokesFar: true });

    /// <summary>What the buildings keep about power, in entity-id order, then the Workers at the wheels. Nothing at all in a mode without power or any other work by hand.</summary>
    private void WalkPower(IStateWalker walker)
    {
        if (Mode.Power == null && !HasKnowHow)
        {
            return;
        }

        foreach (BuildingState building in _buildings)
        {
            building.Power.Walk(walker);
        }

        WalkList(walker, _wheelJobs, job => WheelJob.Walk(walker, job));
    }
}
