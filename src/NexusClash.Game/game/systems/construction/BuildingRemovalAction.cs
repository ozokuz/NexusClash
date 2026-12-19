namespace NexusClash.Systems.Construction;

/// <summary>Which building removal Order a player gives: start or cancel a Deconstruct, or Demolish. Sent over LAN.</summary>
public enum BuildingRemovalAction : byte
{
    Deconstruct = 1,
    CancelDeconstruct = 2,
    Demolish = 3,
}
