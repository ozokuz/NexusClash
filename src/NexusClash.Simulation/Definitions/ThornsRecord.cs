using System;

namespace NexusClash.Simulation.Definitions;

/// <summary>A building that pricks: each hit from no farther than <paramref name="Reach"/> metres costs whoever dealt it <paramref name="Damage"/> HP.</summary>
public sealed record ThornsRecord(int Damage, float Reach)
{
    internal void RequireSane(string owner)
    {
        if (Damage < 1 || Reach <= 0f)
        {
            throw new ArgumentException($"The thorns of {owner} prick nobody.");
        }
    }
}
