namespace NexusClash.Simulation.Buildings;

/// <summary>What a building was upgraded to. It is asked once and can't be taken back. Sent over LAN: append only.</summary>
public enum UpgradeKind
{
    None = 0,

    /// <summary>A second machine: more goes in and more comes out.</summary>
    Bigger = 1,

    /// <summary>It leaves no waste and burns less fuel.</summary>
    Cleaner = 2,

    /// <summary>A home for more people.</summary>
    UpperFloor = 3,

    /// <summary>A home whose family stays inside in a Storm.</summary>
    Stove = 4,
}
