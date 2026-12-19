namespace NexusClash.Systems.FogOfWar;

/// <summary>Fog-of-war visibility state for a grid cell or world entity.</summary>
public enum VisibilityState : byte
{
    Unexplored = 0,
    Explored = 1,
    Visible = 2
}
