namespace NexusClash.Data;

/// <summary>What kind of building it is to somebody who looks for it in the build bar. A Match mode puts one or more of these on a page (<see cref="Match.BuildPageDefinition"/>).</summary>
public enum BuildGroup
{
    /// <summary>What a Side lives and trains in, and everything that fits nowhere else.</summary>
    Base,
    Stations,

    /// <summary>Factories of materials.</summary>
    Industry,

    /// <summary>Factories of what people eat, wear and enjoy.</summary>
    Household,

    /// <summary>Factories of tools, parts and machines.</summary>
    Machines,

    /// <summary>What Goods are stored in and travel on.</summary>
    Logistics,

    /// <summary>What makes, carries and stores power.</summary>
    Power,

    /// <summary>What a Side studies in, and what the technologies it learns let it build.</summary>
    Research,

    /// <summary>What brings Goods on where no road or line does.</summary>
    Supply,

    /// <summary>What keeps a Storm off, catches it or changes it.</summary>
    Weather,

    /// <summary>What stands only in Glades.</summary>
    Glades,
}
