namespace NexusClash.Data;

/// <summary>What the build bar puts together when there are more buildings than keys, in the order of its groups.</summary>
public enum BuildGroup
{
    /// <summary>What a Side lives and trains in, and everything that fits nowhere else.</summary>
    Base,
    Stations,

    /// <summary>Factories of materials, parts and machines.</summary>
    Industry,

    /// <summary>Factories of what people eat, wear and enjoy.</summary>
    Household,
}
