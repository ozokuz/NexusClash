using GdUnit4;
using NexusClash.Tools;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Simulation.Definitions;
using static GdUnit4.Assertions;

namespace NexusClash.Tests.Entities.Buildings;

/// <summary>A building's authored crew reaches the simulation as its record.</summary>
[TestSuite]
public sealed class CrewMemberDefinitionTests
{
    [TestCase]
    [RequireGodotRuntime]
    public void ABuildingRecordHoldsWhoCrewsItAndHowFastItWorksEmpty()
    {
        BuildingDefinition tower = new()
        {
            Id = "tower",
            Places = 1,
            CrewMembers = [new CrewMemberDefinition { Unit = "worker", Speed = 0.5f }],
            EmptyCrewSpeed = 1f,
        };

        AssertThat(tower.ToRecord().Crew).IsEqual(new CrewRecord { Members = [new CrewMemberRecord(UnitIds.Worker, 0.5f)], EmptySpeed = 1f });
        AssertThat(new BuildingDefinition { Id = "shed", Places = 1 }.ToRecord().Crew).IsNull();
    }
}
