using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Events;

/// <summary>Somebody who tells a Side which event comes after the next one (Match.Foresight.cs). What was told comes true, so it is kept here.</summary>
internal interface IForesees
{
    /// <summary>True as long as there is a Side to tell.</summary>
    bool HasListener { get; }

    /// <summary>The event that was told of; null for none.</summary>
    DefinitionId? Foreseen { get; set; }

    /// <summary>After how many others it comes.</summary>
    int ForeseenAs { get; set; }
}
