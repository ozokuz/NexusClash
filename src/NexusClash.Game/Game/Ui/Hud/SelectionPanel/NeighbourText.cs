using Godot;
using NexusClash.Simulation.Buildings;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>The words for what buildings get from their neighbours, on the Info card and in the placement preview.</summary>
public static class NeighbourText
{
    /// <summary>"2 neighbours (1 fits): +24% work speed", with "+2 for a while" where a Hero adds some; empty without neighbours or without the rule.</summary>
    /// <param name="isCombatOff">Nobody deals damage in such a mode, so taking less is not worth a word.</param>
    public static string Bonus(NeighbourBonus? bonus, bool isCombatOff)
    {
        if (bonus is not { } known || known.Count + known.Extra == 0 || (isCombatOff && !known.SpeedsWork))
        {
            return string.Empty;
        }

        string count = known.Count == 1 ? "1 neighbour" : $"{known.Count} neighbours";
        string fitting = known.Fitting > 0 ? $" ({known.Fitting} {(known.Fitting == 1 ? "fits" : "fit")})" : string.Empty;
        string extra = known.Extra > 0 ? $" +{known.Extra} for a while" : string.Empty;
        return $"{count}{fitting}{extra}: {Share(known.SpeedsWork, known.Share)}";
    }

    /// <summary>What the building being placed would do for one it touches: "Fits: +16% work speed", "-8% damage taken", "No more neighbours count"; empty for less damage where nobody deals any.</summary>
    public static string Gain(NeighbourGain gain, bool isCombatOff)
    {
        if (isCombatOff && !gain.After.SpeedsWork)
        {
            return string.Empty;
        }

        float added = gain.After.Share - gain.Before.Share;
        string text = Percent(added) > 0 ? Share(gain.After.SpeedsWork, added) : "No more neighbours count";
        return gain.Fits ? $"Fits: {text}" : text;
    }

    private static string Share(bool speedsWork, float share) => speedsWork ? $"+{Percent(share)}% work speed" : $"-{Percent(share)}% damage taken";

    private static int Percent(float share) => Mathf.RoundToInt(share * 100f);
}
