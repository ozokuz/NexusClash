using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events.Effects;

/// <summary>For the rest of the match Survey parties of the winner go <paramref name="PerMille"/> thousandths as fast. With a <paramref name="Toll"/> so do those of rivals, and each of them pays the winner that many Credits as it sets off, if it can.</summary>
public sealed record ShortenSurveys(int PerMille, int Toll) : EventEffect
{
    internal override void Apply(IEventHost host, ContestResult result)
    {
        foreach (SideId side in result.Winners)
        {
            host.ShortenSurveys(side, this);
        }
    }

    internal override void RequireSane(string owner, MatchModeRecord mode) => Require(mode is { Glades.Survey: not null, Economy: not null } && PerMille > 1000 && Toll >= 0, owner);
}
