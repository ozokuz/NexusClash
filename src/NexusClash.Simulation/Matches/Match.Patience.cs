using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Simulation.Weather;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The patience all Sides share (<see cref="PatienceRecord"/>, ADR 0059): what lowers and raises it, who did how much of that, and what comes of it. A world without any holds and walks none of this.
/// </summary>
public sealed partial class Match
{
    /// <summary>Parts of a point, so that a single load counts.</summary>
    private const int PatienceUnit = 10_000;

    /// <summary>The number, in parts of a point.</summary>
    private int _patience;

    /// <summary>How much each Side took of each Good, gave of each and planted, in the order of the rules. The list everybody sees.</summary>
    private int[][] _patienceDeeds = [];

    /// <summary>What each Side took since buildings last closed for it, in parts of a point.</summary>
    private int[] _tookSince = [];

    private PatienceRecord? PatienceRules => Environment.Patience;

    /// <summary>What is left of it, from 0 to 100; null in a world without.</summary>
    public int? Patience => PatienceRules == null ? null : (_patience + PatienceUnit - 1) / PatienceUnit;

    private void StartPatience()
    {
        if (PatienceRules is PatienceRecord rules)
        {
            _patience = rules.Start * PatienceUnit;
            _patienceDeeds = [.. _sides.Select(_ => new int[rules.Takes.Count + rules.Cares.Count + 1])];
            _tookSince = new int[_sides.Count];
        }
    }

    /// <summary>How a test or a screenshot sets it.</summary>
    public void StagePatience(int points) => _patience = points * PatienceUnit;

    /// <summary><paramref name="side"/> took <paramref name="amount"/> of <paramref name="good"/> out of the land.</summary>
    private void NoteTaken(SideId side, DefinitionId good, int amount)
    {
        if (PatienceRules is not PatienceRecord rules || amount <= 0 || side == SideId.Neutral)
        {
            return;
        }

        for (int i = 0; i < rules.Takes.Count; i++)
        {
            if (rules.Takes[i].Good == good)
            {
                int points = ShareOfPatience(amount * (PatienceUnit / 100) * rules.Takes[i].PerHundred);
                _patienceDeeds[(int)side][i] += amount;
                _tookSince[(int)side] += points;
                ChangePatience(rules, -points);
            }
        }
    }

    /// <summary><paramref name="side"/> planted something that grows.</summary>
    private void NotePlanted(SideId side)
    {
        if (PatienceRules is PatienceRecord { PlantPoints: > 0 } rules && side != SideId.Neutral)
        {
            _patienceDeeds[(int)side][^1]++;
            ChangePatience(rules, ShareOfPatience(rules.PlantPoints * PatienceUnit));
        }
    }

    private int ShareOfPatience(int parts) => (int)((long)parts * PatienceRecord.FullSides / _sides.Count);

    private void ChangePatience(PatienceRecord rules, int parts)
    {
        int before = Patience!.Value;
        _patience = SimMath.Clamp(_patience + parts, 0, 100 * PatienceUnit);
        foreach (int mark in rules.Marks)
        {
            if (before > mark && Patience <= mark)
            {
                _tickEvents.Add(new PatienceSank(_tick, SideId.Neutral, default, mark));
            }
        }
    }

    private OrderRejection GivePatience(SideId issuer, MatchOrder order)
    {
        if (PatienceRules is not PatienceRecord rules || order.Definition is not DefinitionId good || rules.Cares.ToList().FindIndex(care => care.Good == good) is not (>= 0 and int index))
        {
            return OrderRejection.InvalidOrder;
        }

        PatienceCare given = rules.Cares[index];
        if (_patience >= 100 * PatienceUnit)
        {
            return OrderRejection.PatienceFull;
        }

        if (!Goods.TryCharge(issuer, GoodsContext.SideWide, [new GoodAmount(given.Good, given.Amount)]))
        {
            return OrderRejection.NotAffordable;
        }

        _patienceDeeds[(int)issuer][rules.Takes.Count + index] += given.Amount;
        ChangePatience(rules, ShareOfPatience(given.Points * PatienceUnit));
        _tickEvents.Add(new PatienceGiven(_tick, issuer, HqPlaceOf(issuer), given.Good, given.Amount));
        return OrderRejection.None;
    }

    /// <summary>At 0 the worst comes: a Storm within seconds, or where no Storms come, closed buildings. While a Storm is on it waits for its end.</summary>
    private void TickPatience()
    {
        if (PatienceRules is not PatienceRecord rules || _patience > 0 || IsStormOn || _outcome.IsOver)
        {
            return;
        }

        _patience = rules.AfterShake * PatienceUnit;
        _tickEvents.Add(new PatienceSank(_tick, SideId.Neutral, default, 0));
        if (Weather is not WeatherState weather)
        {
            CloseForTaking(new CloseClaims(rules.ClosedSeconds, 0, MostForWhoTookMost: true));
            return;
        }

        if (weather.Phase == WeatherPhase.Calm || weather.TicksLeft > rules.ShakeSeconds * TickRate.TicksPerSecond)
        {
            weather.Turn(WeatherPhase.Omen, rules.ShakeSeconds * TickRate.TicksPerSecond);
            FollowWeather();
        }
    }

    /// <summary>How much longer the Storm that breaks now lasts for want of patience, in ticks.</summary>
    private int ImpatientTicks() => PatienceRules is not PatienceRecord rules ? 0
        : (int)((long)Mode.Weather!.StormSeconds * TickRate.TicksPerSecond * rules.LongerPercent * ((100 * PatienceUnit) - _patience) / (100L * 100 * PatienceUnit));

    /// <summary>Closes one building of every owner, and one more of the one who took the most since the last time, when only one did.</summary>
    private void CloseForTaking(CloseClaims effect)
    {
        CloseOneOfEach(effect);
        if (!effect.MostForWhoTookMost || PatienceRules == null)
        {
            return;
        }

        SideId[] owners = [.. _sides.Where(side => !IsBranch(side) && !IsOutOfPlay(side))];
        int TookBy(SideId owner) => _sides.Where(side => OwnerOf(side) == owner).Sum(side => _tookSince[(int)side]);
        int most = owners.Select(TookBy).DefaultIfEmpty().Max();
        if (most > 0 && owners.Count(owner => TookBy(owner) == most) == 1)
        {
            SideId greedy = owners.First(owner => TookBy(owner) == most);
            List<BuildingState> left = ClosableOf(greedy);
            if (left.Count > 0)
            {
                CloseFor(left[EventRandom.Next(0, left.Count)], works => works.Close((int)TicksOf(effect.Seconds)));
            }
        }

        System.Array.Clear(_tookSince);
    }

    internal PatienceView? PatienceViewOf()
    {
        if (PatienceRules is not PatienceRecord rules)
        {
            return null;
        }

        List<PatienceDeedView> deeds = [];
        foreach (SideId side in _sides)
        {
            int[] own = _patienceDeeds[(int)side];
            for (int i = 0; i < own.Length; i++)
            {
                if (own[i] > 0)
                {
                    (PatienceDeed kind, DefinitionId? good, int points) = i < rules.Takes.Count ? (PatienceDeed.Took, rules.Takes[i].Good, -PointsOf(own[i], rules.Takes[i].PerHundred, 100))
                        : i < own.Length - 1 ? (PatienceDeed.Gave, rules.Cares[i - rules.Takes.Count].Good, PointsOf(own[i], rules.Cares[i - rules.Takes.Count].Points, rules.Cares[i - rules.Takes.Count].Amount))
                        : (PatienceDeed.Planted, (DefinitionId?)null, PointsOf(own[i], rules.PlantPoints, 1));
                    deeds.Add(new PatienceDeedView(side, kind, good, own[i], points));
                }
            }
        }

        return new PatienceView(Patience!.Value, [.. deeds]);

        int PointsOf(int amount, int points, int each) => (int)((long)amount * points * PatienceRecord.FullSides / ((long)each * _sides.Count));
    }

    private void WalkPatience(IStateWalker walker)
    {
        if (PatienceRules == null)
        {
            return;
        }

        walker.Walk(ref _patience);
        walker.Walk(ref _longerStormTicks);
        foreach (int[] own in _patienceDeeds)
        {
            for (int i = 0; i < own.Length; i++)
            {
                walker.Walk(ref own[i]);
            }
        }

        for (int i = 0; i < _tookSince.Length; i++)
        {
            walker.Walk(ref _tookSince[i]);
        }
    }
}
