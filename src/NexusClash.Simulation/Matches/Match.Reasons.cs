using System.Collections.Immutable;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Reasons;

namespace NexusClash.Simulation.Matches;

/// <summary>Why a building stands still, in a Match mode where Goods lie in stores. It is worked out from the state whenever somebody asks and kept nowhere.</summary>
public sealed partial class Match
{
    /// <summary>How old a reason in a view may be: a fifth of a second, which nobody notices, for a sixth of the work.</summary>
    internal const int ShownReasonTicks = 6;

    /// <summary>The chain of reasons why <paramref name="building"/> does nothing, as its own Side may know it; null while it works, has nothing to do or is neutral.</summary>
    internal Standstill? WhyStopped(BuildingState building, ImmutableArray<ReasonRule>? rules = null) =>
        _stores is not LocalStores stores || !building.IsAlive || building.Side == SideId.Neutral ? null : new ReasonSearch(this, stores, building.Side, rules ?? ReasonRules.All).Follow(building.Id);

    /// <summary>
    /// <see cref="WhyStopped"/> as views show it: worked out again only every <see cref="ShownReasonTicks"/> ticks, on other ticks for other buildings,
    /// and once for everyone who looks. It is no part of the match: nothing in play may read it, and no Keyframe or hash has it.
    /// </summary>
    internal Standstill? ShownReasonOf(BuildingState building)
    {
        if (_stores is not LocalStores stores)
        {
            return null;
        }

        if (building.ShownReason is not { } shown || IsOld(shown.At, building.Id) || !new ReasonSearch(this, stores, building.Side, ReasonRules.All).CanName(shown.Reason))
        {
            building.ShownReason = shown = (_tick, WhyStopped(building));
        }

        return shown.Reason;
    }

    private bool IsOld(long at, EntityId building) => at != _tick && (_tick - at >= ShownReasonTicks || (_tick + building.Value) % ShownReasonTicks == 0);

    /// <summary>Makes the next view work out every reason again, after something was staged between two ticks.</summary>
    public void ForgetShownReasons()
    {
        foreach (BuildingState building in _buildings)
        {
            building.ShownReason = null;
        }
    }
}
