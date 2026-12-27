using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Orders;

namespace NexusClash.Simulation.Matches;

/// <summary>
/// The Claims of a Match mode that has them (<see cref="LandRecord"/>): how many each Side has, what uses them, and the Charters
/// that bring more. A mode without them holds and walks none of this, and nothing in it needs a Claim.
/// </summary>
public sealed partial class Match
{
    /// <summary>Every Side's Claims, in Seat order; empty in a mode without them.</summary>
    private SideLand[] _land = [];

    /// <summary>The rules for Claims; null in a mode without them.</summary>
    private LandRecord? LandRules => Mode.Economy?.Land;

    /// <summary>True in a mode where a Side can come to own what another Faction built: buildings change hands with their land.</summary>
    private bool AreBuildingsBought => LandRules != null;

    /// <summary>The Claims and Charters of <paramref name="side"/>; null in a mode without them. A Branch has those of its owner.</summary>
    public SideLand? LandOf(SideId side) => Array.Find(_land, land => land.Side == OwnerOf(side));

    /// <summary>How many Claims <paramref name="side"/> has, in use or not.</summary>
    public int ClaimsOf(SideId side) => LandOf(side)?.Claims ?? 0;

    /// <summary>How many Claims of <paramref name="side"/>, its owner and that one's other Branches are under a stake or a building that needs one. One being taken down keeps its Claim until it is gone.</summary>
    public int ClaimsInUseOf(SideId side)
    {
        if (_land.Length == 0)
        {
            return 0;
        }

        int inUse = _stakes.Count(stake => OwnerOf(stake.Side) == OwnerOf(side));
        foreach (BuildingState building in _buildings)
        {
            if (OwnerOf(building.Side) == OwnerOf(side) && UsesClaim(building))
            {
                inUse++;
            }
        }

        return inUse;
    }

    /// <summary>True while <paramref name="building"/>, finished or not, takes up a Claim of its Side.</summary>
    private bool UsesClaim(BuildingState building) =>
        _land.Length > 0 && building.IsAlive && Definitions.GetBuilding(building.Definition).NeedsClaim;

    private void OpenLand()
    {
        if (LandRules is LandRecord rules)
        {
            _land = [.. _sides.Select(side => new SideLand(side, rules.OpeningClaims))];
        }
    }

    /// <summary>Raises the next Charter of <paramref name="issuer"/> at its HQ: its cost goes, its Claims come at once.</summary>
    private OrderOutcome SubmitRaiseCharter(SideId issuer, OrderTag tag)
    {
        OrderRejection rejection = RaiseCharter(issuer);
        return OrderOutcome.Of(tag, MatchOrderKind.RaiseCharter, rejection);
    }

    private OrderRejection RaiseCharter(SideId side)
    {
        if (LandRules is not LandRecord rules || LandOf(side) is not SideLand land)
        {
            return OrderRejection.InvalidOrder;
        }

        if (land.Charters >= rules.Charters.Count)
        {
            return OrderRejection.NoMoreCharters;
        }

        if (CountFinishedHqs(side) == 0)
        {
            return OrderRejection.NeedsHq;
        }

        CharterRecord charter = CharterFor(side, rules, land);
        if (!Goods.CanAfford(side, GoodsContext.SideWide, charter.Goods))
        {
            return OrderRejection.NotAffordable;
        }

        OrderRejection rejection = Pay(side, Credits.Of(charter.Credits), charter.Goods);
        if (rejection != OrderRejection.None)
        {
            return rejection;
        }

        Goods.TryCharge(side, GoodsContext.SideWide, charter.Goods);
        land.RaiseCharter(rules.ClaimsPerCharter);
        return OrderRejection.None;
    }

    /// <summary>The next Charter of <paramref name="side"/>, which has one left, for what it costs it today.</summary>
    internal CharterRecord CharterFor(SideId side, LandRecord rules, SideLand land) => rules.Charters[land.Charters].At(CostPerMilleOf(side, LoweredCost.Charters));

    /// <summary>A Defeated Side keeps no ground.</summary>
    private void DropStakesOf(SideId side)
    {
        _stakes.RemoveAll(stake => stake.Side == side);
        _stakeErrands.RemoveAll(errand => !_unitsById.TryGetValue(errand.Unit, out Units.UnitState? unit) || unit.Side == side);
    }

    /// <summary>Each Side's Claims in Seat order, then the stakes, the Workers' errands to them and the buildings for sale. Nothing at all in a mode without Claims.</summary>
    private void WalkLand(IStateWalker walker)
    {
        if (_land.Length == 0)
        {
            return;
        }

        foreach (SideLand land in _land)
        {
            land.Walk(walker);
        }

        WalkList(walker, _stakes, stake =>
        {
            StakeState walked = stake ?? new StakeState();
            walked.Walk(walker);
            return walked;
        });
        WalkList(walker, _stakeErrands, errand => StakeErrand.Walk(walker, errand));
        WalkList(walker, _forSale, offer => BuildingOffer.Walk(walker, offer));
    }

    /// <summary>The count of <paramref name="list"/>, then each entry through <paramref name="walk"/>, which gets the default when reading.</summary>
    internal static void WalkList<T>(IStateWalker walker, List<T> list, Func<T?, T> walk)
    {
        int count = list.Count;
        walker.Walk(ref count);
        T[] entries = walker.IsReading ? new T[count] : [.. list];
        for (int i = 0; i < count; i++)
        {
            entries[i] = walk(entries[i]);
        }

        if (walker.IsReading)
        {
            list.Clear();
            list.AddRange(entries);
        }
    }
}
