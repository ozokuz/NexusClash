using Godot;
using NexusClash.Match;
using NexusClash.Ui.Hud.Mood;

namespace NexusClash.Ui.Hud;

/// <summary>How the player's people feel: the panel that says why, which the word on the Stockpile bar opens too.</summary>
public sealed partial class ArenaHudController
{
    [Export] private MoodPanel _mood = null!;

    [Export] private SqueakSounds _squeaks = null!;

    public MoodPanel Mood => _mood;

    private void BindMood(MatchController? match)
    {
        _mood.Bind(match, match?.ControlledSeat);
        _squeaks.Bind(match, match?.ControlledSeat);
    }
}
