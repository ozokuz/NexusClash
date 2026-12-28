using System.Collections.Generic;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Movement;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// Fires in a match with a fill. A strike lights one, which goes from piece to piece and takes no more than <see cref="StrikesRecord.FireMost"/> in all. Each burns for a while before
/// it is known what is left of it, and a piece that burns down is used up like any other. It harms nothing else, and nobody is kept from working on what burns.
/// Without a fill a strike takes its part of each Deposit at once (Match.Hazards.cs).
/// </summary>
public sealed partial class Match
{
    private readonly List<Fire> _fires = [];

    /// <summary>What burns now. It follows from <see cref="_fires"/>, so it isn't walked.</summary>
    private readonly HashSet<EntityId> _burning = [];

    /// <summary>True while Deposit <paramref name="id"/> burns.</summary>
    internal bool IsBurning(EntityId id) => _burning.Contains(id);

    /// <summary>Lights <paramref name="struck"/>, unless it burns already.</summary>
    private void LightFire(StrikesRecord strikes, DepositState struck)
    {
        if (_burning.Contains(struck.Id))
        {
            return;
        }

        Fire fire = new() { HarmPercent = strikes.DepositHarm * StormStrengthAt(struck.Position) / 100 };
        Ignite(fire, strikes, struck);
        _fires.Add(fire);
    }

    private void Ignite(Fire fire, StrikesRecord strikes, DepositState deposit)
    {
        fire.Caught.Add(new Burning(deposit.Id, SimMath.Max(1, TicksIn(strikes.FireSeconds))));
        _burning.Add(deposit.Id);
    }

    private void TickFires()
    {
        if (_fires.Count == 0)
        {
            return;
        }

        foreach (Fire fire in _fires)
        {
            // What catches now has its first tick with the next.
            int count = fire.Caught.Count;
            for (int i = 0; i < count; i++)
            {
                if (fire.Caught[i] is { TicksLeft: > 0 } burning)
                {
                    fire.Caught[i] = burning with { TicksLeft = Burn(fire, burning) };
                }
            }
        }

        _fires.RemoveAll(static fire => !fire.Caught.Exists(burning => burning.TicksLeft > 0));
    }

    /// <summary>One tick of <paramref name="burning"/>. Returns how many it has left.</summary>
    private int Burn(Fire fire, Burning burning)
    {
        DepositState deposit = _deposits.TryGet(burning.Deposit, out DepositState? found) ? found : throw new System.InvalidOperationException($"No Deposit {burning.Deposit} burns.");
        if (deposit.IsDepleted)
        {
            // Somebody felled it first.
            _burning.Remove(deposit.Id);
            return 0;
        }

        int left = burning.TicksLeft - 1;
        if (left == burning.TicksInAll / 2 && FindStrikes() is StrikesRecord strikes)
        {
            Spread(fire, strikes, deposit);
        }

        if (left == 0)
        {
            _burning.Remove(deposit.Id);
            BurnOut(fire, deposit);
        }

        return left;
    }

    /// <summary>Lets the fire go over to the tall Deposits around <paramref name="from"/>, as long as it has taken fewer than it may.</summary>
    private void Spread(Fire fire, StrikesRecord strikes, DepositState from)
    {
        List<BuildingState> roofs = RoofsAtWork();
        foreach (DepositState next in _deposits.Near(from.Position, strikes.FireReach))
        {
            if (fire.Caught.Count >= strikes.FireMost)
            {
                return;
            }

            if (!_burning.Contains(next.Id) && IsTall(next, out _) && UnitMover.FlatDistance(next.Position, from.Position) <= strikes.FireReach
                && !fire.Caught.Exists(caught => caught.Deposit == next.Id) && !IsUnderRoof(next, roofs) && EventRandom.Next(0, 100) < strikes.FirePercent)
            {
                Ignite(fire, strikes, next);
            }
        }
    }

    /// <summary>
    /// A Deposit loses the part that a strike takes. A piece of a fill holds so little that it burns down as often as that instead, and else stands as it was:
    /// that takes as much in all, and leaves gaps rather than a thinner wood.
    /// </summary>
    private void BurnOut(Fire fire, DepositState deposit)
    {
        if (deposit.Fill == null)
        {
            Extract(deposit, (int)((long)deposit.MaxYield * fire.HarmPercent / 100));
        }
        else if (EventRandom.Next(0, 100) < fire.HarmPercent)
        {
            Extract(deposit, SimMath.Max(1, deposit.RemainingYield));
        }
    }

    /// <summary>What strikes in the Storms of this world, also when none is on or the one that is brings no Lightning; null when nothing does.</summary>
    private StrikesRecord? FindStrikes() => StrikesOf(Environment.Storm!);

    private void WalkFires(IStateWalker walker)
    {
        if (!HasFills || _weather == null)
        {
            return;
        }

        WalkList(walker, _fires, fire => Fire.Walk(walker, fire ?? new Fire()));
        if (walker.IsReading)
        {
            _burning.Clear();
            foreach (Fire fire in _fires)
            {
                foreach (Burning burning in fire.Caught)
                {
                    if (burning.TicksLeft > 0)
                    {
                        _burning.Add(burning.Deposit);
                    }
                }
            }
        }
    }

    /// <summary>What one strike lit.</summary>
    private sealed class Fire
    {
        private int _harmPercent;

        /// <summary>What it takes of what it burns, in percent: more in a stronger Storm.</summary>
        public int HarmPercent { get => _harmPercent; init => _harmPercent = value; }

        /// <summary>All it has caught so far, in that order, also what has burnt out.</summary>
        public List<Burning> Caught { get; } = [];

        public static Fire Walk(IStateWalker walker, Fire fire)
        {
            walker.Walk(ref fire._harmPercent);
            WalkList(walker, fire.Caught, burning =>
            {
                int deposit = burning.Deposit.Value;
                int ticksInAll = burning.TicksInAll;
                int ticksLeft = burning.TicksLeft;
                walker.Walk(ref deposit);
                walker.Walk(ref ticksInAll);
                walker.Walk(ref ticksLeft);
                return new Burning(new EntityId(deposit), ticksInAll) { TicksLeft = ticksLeft };
            });
            return fire;
        }
    }

    /// <summary>A Deposit that burns for <paramref name="TicksInAll"/>, or has.</summary>
    private readonly record struct Burning(EntityId Deposit, int TicksInAll)
    {
        /// <summary>For how much longer; 0 once it is over.</summary>
        public int TicksLeft { get; init; } = TicksInAll;
    }
}
