using System.Threading.Tasks;
using Godot;
using NexusClash.Systems.Lan;

namespace NexusClash.App;

/// <summary>
/// The scene between the one before and a match whose Map isn't there yet, such as a Guest's or a Replay's. It waits while the Map is generated on another thread, so the window answers,
/// <see cref="LoadingPicture"/> moves and a LAN session goes on. Another change of scene ends the wait.
/// </summary>
public sealed partial class MatchLoading : Node
{
    private readonly Task _map;
    private bool _isLan;

    /// <summary>Godot makes one without arguments when it reloads its scripts.</summary>
    public MatchLoading() => _map = Task.CompletedTask;

    private MatchLoading(Task map)
    {
        _map = map;
        Name = nameof(MatchLoading);
    }

    /// <summary>Changes the scene to one that waits for <paramref name="map"/> and then loads the match.</summary>
    public static void Begin(SceneTree tree, Task map) => tree.ChangeSceneToNode(new MatchLoading(map));

    public override void _Ready() => _isLan = LanSession.From(this)?.IsLanMatch ?? false;

    public override void _Process(double delta)
    {
        if (_isLan && LanSession.From(this) is not { IsLanMatch: true })
        {
            // The Host closed the session meanwhile. A lost connection keeps it until the match has told the player.
            SceneRoutes.LoadTitleScene();
            return;
        }

        if (_map.IsCompleted)
        {
            // One that failed is asked for again there, and says why.
            SetProcess(false);
            GetTree().ChangeSceneToFile(SceneRoutes.MatchScenePath);
        }
    }
}
