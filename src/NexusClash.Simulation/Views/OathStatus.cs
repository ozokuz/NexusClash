using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Views;

/// <summary>The ids in the Rule state of Oaths (<see cref="OathsRecord.Rule"/>); a Faction's texts for them are authored under these.</summary>
public static class OathStatus
{
    /// <summary>An Oath is sworn. Public, with its progress and time left.</summary>
    public static readonly DefinitionId Sworn = new("sworn");

    /// <summary>The last Oath was kept, or broken. Public, with the time until new ones are offered.</summary>
    public static readonly DefinitionId Kept = new("kept");
    public static readonly DefinitionId Broken = new("broken");

    /// <summary>The Side's Units deal less damage after a broken Oath. Public, with the time left.</summary>
    public static readonly DefinitionId Weakened = new("weakened");

    /// <summary>The Side may choose an Oath. Private.</summary>
    public static readonly DefinitionId Offered = new("offered");

    /// <summary>The Side needs a finished building to be offered any. Private.</summary>
    public static readonly DefinitionId NoPlace = new("no_place");

    /// <summary>What <paramref name="task"/> counts.</summary>
    public static DefinitionId MeasureOf(OathTask task) => task switch
    {
        OathTask.DestroyBuildings => new("destroyed"),
        OathTask.DefeatCombatUnits => new("defeated"),
        OathTask.LoseNobody => new("hurt"),
        OathTask.HoldGround => new("forward"),
        OathTask.RetrainFighters => new("retrained"),
        _ => new("finished"),
    };

    /// <summary>The seconds that <see cref="OathTask.HoldGround"/> has lasted without a break.</summary>
    public static readonly DefinitionId Held = new("held");
}
