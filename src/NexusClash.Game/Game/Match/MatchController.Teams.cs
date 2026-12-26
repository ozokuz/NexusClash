using System.Collections.Generic;
using System.Linq;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>
/// The match's Sides and Teams, from its Format: "enemy" means "on another Team" everywhere, and
/// allies share their sight. A Side that was bought out is on its buyer's Team from then on.
/// </summary>
public sealed partial class MatchController
{
    /// <summary>How many Sides the match has and how they form Teams.</summary>
    public MatchFormat Format => _config?.Format ?? MatchFormat.OneVsOne;

    /// <summary>The Sides of this match, one per Seat in Seat order.</summary>
    public IReadOnlyList<SideId> Sides => MatchFormats.Sides(Format);

    /// <summary>The Side <paramref name="side"/> is a Branch of, or itself while nobody bought it out.</summary>
    public SideId OwnerOf(SideId side) => _simulation?.OwnerOf(side) ?? (_lastView is { Buyouts: { Done.Count: > 0 } } view ? view.OwnerOf(side) : side);

    /// <summary>The Team <paramref name="side"/> is on now.</summary>
    public TeamId TeamOf(SideId side) => MatchFormats.TeamOf(Format, OwnerOf(side));

    /// <summary>True when <paramref name="a"/> and <paramref name="b"/> are on the same Team (or are the same Side).</summary>
    public bool AreAllies(SideId a, SideId b) => MatchFormats.AreAllies(Format, OwnerOf(a), OwnerOf(b));

    /// <summary>
    /// True when <paramref name="a"/> and <paramref name="b"/> are allies in <paramref name="match"/>'s
    /// Format; without a match only a Side is its own ally.
    /// </summary>
    public static bool AreAllied(MatchController? match, SideId a, SideId b) => match?.AreAllies(a, b) ?? a == b;

    /// <summary>The Sides on another Team than <paramref name="side"/>: those it fights, in Seat order.</summary>
    public IReadOnlyList<SideId> EnemiesOf(SideId side) => HasBranches ? [.. Sides.Where(other => !AreAllies(side, other))] : MatchFormats.EnemiesOf(Format, side);

    /// <summary>The Sides on <paramref name="side"/>'s Team, itself included, in Seat order.</summary>
    public IReadOnlyList<SideId> AlliesOf(SideId side) => HasBranches ? [.. Sides.Where(other => AreAllies(side, other))] : MatchFormats.AlliesOf(Format, side);

    private bool HasBranches => _lastView?.Buyouts?.Done.Count > 0;

    /// <summary>The partner that the Side the local player gives Orders for can send Goods and Credits to now; null for none, as in every mode without rules for it.</summary>
    public SideId? PartnerToSendTo
    {
        get
        {
            if (PartnerRules == null || ControlledSeat is not SideId own || own != LocalSide)
            {
                return null;
            }

            foreach (SideId partner in MatchFormats.AlliesOf(Format, own))
            {
                if (partner != own && OwnerOf(partner) == partner && !IsDefeated(partner))
                {
                    return partner;
                }
            }

            return null;
        }
    }

    /// <summary>How trays, Depots and haulers work in the match's mode; null where Goods lie in a Stockpile.</summary>
    public LocalStoresRecord? StoreRules => Definitions?.ModeOrDefault(Config.Mode).Stores;

    /// <summary>What charge does to the Units of this match; null when none has a battery.</summary>
    public BatteriesRecord? BatteryRules => Definitions?.ModeOrDefault(Config.Mode).Batteries;

    /// <summary>What partners may do for each other in the match's mode; null for nothing.</summary>
    public PartnersRecord? PartnerRules => Definitions?.ModeOrDefault(Config.Mode).Economy?.Partners;
}
