using Godot;
using NexusClash.Player;

namespace NexusClash.App;

/// <summary>The keys and buttons the player chose, kept as a section of their own with only what differs from the defaults.</summary>
public sealed partial class GameSettings
{
    private const string BindingsSectionName = "bindings";

    private readonly ControlBindings _bindings = new();
    private bool _isReadingBindings;

    public GameSettings() => _bindings.Changed += SaveBindings;

    /// <summary>What does each action. A change is saved at once.</summary>
    public ControlBindings Bindings
    {
        get
        {
            EnsureLoaded();
            return _bindings;
        }
    }

    private void SaveBindings()
    {
        if (!_isReadingBindings)
        {
            Save();
        }
    }

    private void ReadBindings(ConfigFile cfg)
    {
        _isReadingBindings = true;
        _bindings.ReadFrom(cfg, BindingsSectionName);
        _isReadingBindings = false;
    }
}
