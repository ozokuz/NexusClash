using Godot;

namespace NexusClash.App;

/// <summary>The buses of bus_layout.tres, and which of them each <see cref="AudioCue"/> plays on.</summary>
public static class AudioBuses
{
    public static readonly StringName Master = "Master";
    public static readonly StringName Music = "Music";

    /// <summary>What happens on the Map.</summary>
    public static readonly StringName Effects = "Effects";

    /// <summary>Clicks, and news the player hears wherever they look.</summary>
    public static readonly StringName Interface = "Interface";

    public static StringName Of(AudioCue cue) => cue switch
    {
        AudioCue.Gather or AudioCue.Build or AudioCue.Shoot or AudioCue.Hit or AudioCue.Squeak or AudioCue.TierGrown
            or AudioCue.StormBell or AudioCue.AllClear or AudioCue.Omen or AudioCue.StormBreaks or AudioCue.Thunder or AudioCue.FlareBreaks or AudioCue.DustBreaks
            or AudioCue.GroundStrike or AudioCue.TestBang or AudioCue.GladeOpens or AudioCue.GladeWakes or AudioCue.ForbiddenOpens or AudioCue.RelicRings
            or AudioCue.WreckFalls or AudioCue.WreckLands => Effects,
        _ => Interface
    };
}
