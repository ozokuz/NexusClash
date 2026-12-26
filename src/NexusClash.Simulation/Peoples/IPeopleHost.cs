using NexusClash.Simulation.Definitions;

namespace NexusClash.Simulation.Peoples;

/// <summary>What the wishes of peoples may ask of the match (Match.Peoples.cs). Whatever a new one needs is added here, so that none of them reaches into the match by itself.</summary>
internal interface IPeopleHost
{
    /// <summary>How many finished or unfinished buildings of <paramref name="side"/> stand in the dry river of <paramref name="people"/>, and how many cells of road it laid there.</summary>
    int ThingsInRiverOf(PeopleState people, SideId side);
}
