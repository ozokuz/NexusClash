using System;
using Godot;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Match;

/// <summary>Editor-authored mood of living people, or of one Faction that has its own. <see cref="MoodRecord"/> has the rules in full.</summary>
[GlobalClass]
public sealed partial class MoodDefinition : Resource
{
    /// <summary>The four steps, the worst first.</summary>
    [Export] public MoodStepDefinition[] Steps { get; set; } = [];

    /// <summary>How fast newcomers arrive at a Side with fewer Workers than a match begins with when its step brings nobody.</summary>
    [Export] public float FewWorkersArrivalSpeed { get; set; } = 1f;

    /// <summary>Which needs of its Tier a Side has to go on meeting: each it doesn't costs a step. The numbers of <see cref="TierNeedKind"/>.</summary>
    [Export] public int[] Expects { get; set; } = [];

    /// <summary>How many Units lost or left outside in one cycle cost a step; 0 when nobody minds.</summary>
    [Export] public int LossesPerStep { get; set; }

    /// <summary>From what share of its Units that are hungry its meals count as missing, in percent.</summary>
    [Export(PropertyHint.Range, "0,100,1")] public int HungryPercent { get; set; }

    [Export] public ComfortDefinition[] Comforts { get; set; } = [];

    /// <summary>After how many whole cycles in a row people expect a comfort for good; 0 for never.</summary>
    [Export] public int HabitCycles { get; set; }

    /// <summary>For what share of a cycle something has to be so to count for all of it, in percent.</summary>
    [Export(PropertyHint.Range, "1,100,1")] public int WholePercent { get; set; } = 100;

    /// <summary>What share of its Units a comfort has to reach to count for the Side, in percent.</summary>
    [Export(PropertyHint.Range, "0,100,1")] public int ReachedPercent { get; set; }

    /// <summary>From what share of its homes a stove counts as a comfort, and an upper floor makes people want one more, in percent; 0 when neither matters.</summary>
    [Export(PropertyHint.Range, "0,100,1")] public int HomesPercent { get; set; }

    /// <summary>How far from the edge of a Commons homes use its shelf, in metres.</summary>
    [Export] public float CommonsReach { get; set; }

    /// <summary>The id of the food that takes a comfort away after a cycle of nothing else; empty for none.</summary>
    [Export] public string DullFood { get; set; } = string.Empty;

    /// <summary>How many comforts it takes away.</summary>
    [Export] public int DullFoodCost { get; set; }

    /// <summary>What the only luxury is worth once people had no other for a whole cycle, in half comforts; a comfort is two.</summary>
    [Export] public int OldLuxuryHalves { get; set; }

    /// <summary>How long those who walked out wait for their wish, in seconds.</summary>
    [Export] public int WishSeconds { get; set; }

    /// <summary>For how much of that they stand at the HQ before they go to a Commons, in seconds.</summary>
    [Export] public int AtHqSeconds { get; set; }

    /// <summary>What it says about <paramref name="good"/>; null for one that is no comfort.</summary>
    public ComfortDefinition? ComfortOf(DefinitionId good) => Array.Find(Comforts, comfort => comfort.Good == good.Value);

    public MoodRecord ToRecord() => new()
    {
        Steps = [.. Array.ConvertAll(Steps, step => step.ToRecord())],
        FewWorkersArrivalSpeed = FewWorkersArrivalSpeed,
        Expects = [.. Array.ConvertAll(Expects, kind => (TierNeedKind)kind)],
        LossesPerStep = LossesPerStep,
        HungryPercent = HungryPercent,
        Comforts = [.. Array.ConvertAll(Comforts, comfort => comfort.ToRecord())],
        HabitCycles = HabitCycles,
        WholePercent = WholePercent,
        ReachedPercent = ReachedPercent,
        HomesPercent = HomesPercent,
        CommonsReach = CommonsReach,
        DullFood = Systems.Goods.AuthoredGoods.ToOptionalId(DullFood),
        DullFoodCost = DullFoodCost,
        OldLuxuryHalves = OldLuxuryHalves,
        WishSeconds = WishSeconds,
        AtHqSeconds = AtHqSeconds,
    };
}
