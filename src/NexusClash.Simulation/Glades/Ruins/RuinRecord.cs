using System;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Glades.Ruins;

/// <summary>What makes a building a Ruin: it was in a Glade, so nobody builds one but on an emptied one (<see cref="Rebuilt"/>), and where it stands it changes a rule. Each kind is a record of its own; what it does is in Match.Ruins.cs and the files beside it.</summary>
public abstract record RuinRecord
{
    internal abstract bool IsSane { get; }

    internal void RequireSane(string owner)
    {
        if (!IsSane)
        {
            throw new ArgumentException($"The Ruin {owner} has a number that makes no sense.");
        }
    }
}

/// <summary>
/// No Storm harms, stops or strikes anything within <paramref name="Cells"/> cells of it, whoever's it is. Every Storm that begins while it stands lasts <paramref name="LongerSeconds"/> seconds longer, for everybody.
/// Once it is gone all of those come down there at once: <paramref name="BurstPercent"/> % of the HP of everybody in that circle.
/// </summary>
public sealed record TurnStorms(int Cells, int LongerSeconds, int BurstPercent) : RuinRecord
{
    internal override bool IsSane => Cells >= 1 && LongerSeconds >= 0 && BurstPercent is >= 0 and <= 100;
}

/// <summary>While it stands, no other building of its Side makes the Good it makes. Its recipe goes from Raw resources to that Good in one step.</summary>
public sealed record MakeAlone : RuinRecord
{
    internal override bool IsSane => true;
}

/// <summary>
/// All buildings within <paramref name="Cells"/> cells share what lies in them and in it, whoever's they are: every <paramref name="EverySeconds"/> seconds what one lacks comes out of the others, and what is left over goes down into it.
/// After each Storm <paramref name="GonePerMille"/> thousandths of what lies in it are gone.
/// </summary>
public sealed record ShareGoods(int Cells, int EverySeconds, int GonePerMille) : RuinRecord
{
    internal override bool IsSane => Cells >= 1 && EverySeconds >= 1 && GonePerMille is >= 0 and <= 1000;
}

/// <summary>One lamp of a row. Between two that burn and stand within <paramref name="Cells"/> cells of each other everybody walks at <paramref name="PacePerMille"/> thousandths of their pace, whoever feeds them.</summary>
/// <param name="LightReach">How far beside the line from lamp to lamp somebody is still in their light, in metres.</param>
public sealed record LightWay(int Cells, int PacePerMille, float LightReach) : RuinRecord
{
    internal override bool IsSane => Cells >= 1 && PacePerMille >= 1000 && LightReach > 0f;
}

/// <summary>
/// It is built on an emptied Glade as dangerous as <paramref name="Danger"/>, over what stood in the middle, and works for whoever has it: a rival that brings it down takes it as it stands, with <paramref name="TakenPercent"/> % of its HP.
/// </summary>
public sealed record Rebuilt(GladeDanger Danger, int TakenPercent) : RuinRecord
{
    internal override bool IsSane => Enum.IsDefined(Danger) && TakenPercent is >= 1 and <= 100;
}
