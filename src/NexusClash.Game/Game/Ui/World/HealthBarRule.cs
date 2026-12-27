namespace NexusClash.Ui.World;

/// <summary>When a Unit or building in sight has a health bar over it.</summary>
public enum HealthBarRule
{
    WhenSelected = 0,
    /// <summary>When it is damaged or selected.</summary>
    WhenDamaged = 1,
    Always = 2
}
