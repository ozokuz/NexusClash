using System.Linq;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>The next <paramref name="Crates"/> of a Good pay <paramref name="PerMille"/> thousandths of its price.</summary>
public readonly record struct CrateStep(int Crates, int PerMille);

/// <summary>Pays for every crate that was brought, by when it came: each of <paramref name="Steps"/> after the one before. A Good that not enough came of pays its plain price for all.</summary>
public sealed record PayPerCrate(ValueList<CrateStep> Steps) : EventEffect
{
    /// <summary>What crate number <paramref name="index"/>, from 0, pays in thousandths of its price when all came; those beyond the last step pay like it.</summary>
    public int PerMilleOf(int index)
    {
        int end = 0;
        foreach (CrateStep step in Steps)
        {
            end += step.Crates;
            if (index < end)
            {
                return step.PerMille;
            }
        }

        return Steps[^1].PerMille;
    }

    internal override void Apply(IEventHost host, ContestResult result)
    {
        foreach (SideId side in host.Sides)
        {
            long earned = 0;
            foreach (CratesBrought crates in result.Crates)
            {
                for (int i = 0; crates.Side == side && i < crates.Count; i++)
                {
                    earned += crates.Price.Hundredths * (crates.IsWhole ? PerMilleOf(crates.Before + i) : 1000) / 1000;
                }
            }

            if (earned > 0)
            {
                host.PayForGoods(side, new Credits(earned));
            }
        }
    }

    internal override EventEffect WithPrize(int perMille) => new PayPerCrate([.. Steps.Select(step => step with { PerMille = step.PerMille <= 1000 ? step.PerMille : 1000 + ((step.PerMille - 1000) * perMille / 1000) })]);

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode.Economy != null && Steps.Count > 0 && Steps.All(step => step is { Crates: >= 1, PerMille: >= 0 and <= 100_000 }), owner);
}
