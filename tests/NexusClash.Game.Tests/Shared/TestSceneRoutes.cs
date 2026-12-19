using NexusClash.App;
using NexusClash.Match;

namespace NexusClash.Tests.Shared;

/// <summary>Puts <see cref="SceneRoutes"/> back to a fresh app's state through its own public calls.</summary>
internal static class TestSceneRoutes
{
    /// <summary>The default Match settings, no Replay and no pending request to open Match setup.</summary>
    public static void Reset()
    {
        SceneRoutes.UseMatchSettings(MatchSettings.Default);
        SceneRoutes.TakeOpenMatchSetupRequest();
    }
}
