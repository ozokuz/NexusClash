namespace NexusClash.App;

/// <summary>How the game's window sits on the screen.</summary>
public enum GameWindowMode
{
    Windowed = 0,
    /// <summary>Fills the screen and lets other windows come before it.</summary>
    Borderless = 1,
    /// <summary>Has the screen to itself.</summary>
    Exclusive = 2
}

/// <summary>How fine the shadow of the sun is.</summary>
public enum ShadowQuality
{
    /// <summary>As the <see cref="QualityPreset"/> has it.</summary>
    FromQuality = 0,
    Off = 1,
    Low = 2,
    Medium = 3,
    High = 4
}

/// <summary>How the edges of models are smoothed.</summary>
public enum AntiAliasing
{
    Off = 0,
    Fxaa = 1,
    Msaa2 = 2,
    Msaa4 = 3,
    Msaa8 = 4
}
