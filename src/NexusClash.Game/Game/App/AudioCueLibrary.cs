using Godot;

namespace NexusClash.App;

/// <summary>Editor-authored mapping from each <see cref="AudioCue"/> to the sound effect it plays.</summary>
[GlobalClass]
public sealed partial class AudioCueLibrary : Resource
{
    /// <summary>Gain applied to every cue, so the full-scale source files sit under the game mix.</summary>
    [Export(PropertyHint.Range, "-40,6,0.5,suffix:dB")] public float VolumeDb { get; set; } = -8f;

    [Export] public AudioStream? UiClick { get; set; }
    [Export] public AudioStream? Gather { get; set; }
    [Export] public AudioStream? Build { get; set; }
    [Export] public AudioStream? Shoot { get; set; }
    [Export] public AudioStream? Hit { get; set; }
    [Export] public AudioStream? Victory { get; set; }
    [Export] public AudioStream? Defeat { get; set; }
    [Export] public AudioStream? Error { get; set; }
    [Export] public AudioStream? Alert { get; set; }
    [Export] public AudioStream? Sale { get; set; }
    [Export] public AudioStream? ShareBought { get; set; }
    [Export] public AudioStream? Bell { get; set; }
    [Export] public AudioStream? Buyout { get; set; }
    [Export] public AudioStream? Scheme { get; set; }
    [Export] public AudioStream? Exposed { get; set; }
    [Export] public AudioStream? Gavel { get; set; }
    [Export] public AudioStream? Outbid { get; set; }
    [Export] public AudioStream? Forecast { get; set; }
    [Export] public AudioStream? StormBell { get; set; }
    [Export] public AudioStream? AllClear { get; set; }
    [Export] public AudioStream? Omen { get; set; }
    [Export] public AudioStream? StormBreaks { get; set; }
    [Export] public AudioStream? Thunder { get; set; }
    [Export] public AudioStream? Squeak { get; set; }
    [Export] public AudioStream? FlareBreaks { get; set; }
    [Export] public AudioStream? DustBreaks { get; set; }
    [Export] public AudioStream? TierGrown { get; set; }
    [Export] public AudioStream? RivalTier { get; set; }
    [Export] public AudioStream? EventCall { get; set; }
    [Export] public AudioStream? EventOver { get; set; }
    [Export] public AudioStream? GroundStrike { get; set; }
    [Export] public AudioStream? TestBang { get; set; }
    [Export] public AudioStream? Rumour { get; set; }
    [Export] public AudioStream? GladeOpens { get; set; }
    [Export] public AudioStream? GladeWakes { get; set; }
    [Export] public AudioStream? ForbiddenOpens { get; set; }
    [Export] public AudioStream? Neighbours { get; set; }
    [Export] public AudioStream? RelicRings { get; set; }
    [Export] public AudioStream? WreckFalls { get; set; }
    [Export] public AudioStream? WreckLands { get; set; }

    public AudioStream? Get(AudioCue cue)
    {
        return cue switch
        {
            AudioCue.UiClick => UiClick,
            AudioCue.Gather => Gather,
            AudioCue.Build => Build,
            AudioCue.Shoot => Shoot,
            AudioCue.Hit => Hit,
            AudioCue.Victory => Victory,
            AudioCue.Defeat => Defeat,
            AudioCue.Error => Error,
            AudioCue.Alert => Alert,
            AudioCue.Sale => Sale,
            AudioCue.ShareBought => ShareBought,
            AudioCue.Bell => Bell,
            AudioCue.Buyout => Buyout,
            AudioCue.Scheme => Scheme,
            AudioCue.Exposed => Exposed,
            AudioCue.Gavel => Gavel,
            AudioCue.Outbid => Outbid,
            AudioCue.Forecast => Forecast,
            AudioCue.StormBell => StormBell,
            AudioCue.AllClear => AllClear,
            AudioCue.Omen => Omen,
            AudioCue.StormBreaks => StormBreaks,
            AudioCue.Thunder => Thunder,
            AudioCue.Squeak => Squeak,
            AudioCue.FlareBreaks => FlareBreaks,
            AudioCue.DustBreaks => DustBreaks,
            AudioCue.TierGrown => TierGrown,
            AudioCue.RivalTier => RivalTier,
            AudioCue.EventCall => EventCall,
            AudioCue.EventOver => EventOver,
            AudioCue.GroundStrike => GroundStrike,
            AudioCue.TestBang => TestBang,
            AudioCue.Rumour => Rumour,
            AudioCue.GladeOpens => GladeOpens,
            AudioCue.GladeWakes => GladeWakes,
            AudioCue.ForbiddenOpens => ForbiddenOpens,
            AudioCue.Neighbours => Neighbours,
            AudioCue.RelicRings => RelicRings,
            AudioCue.WreckFalls => WreckFalls,
            AudioCue.WreckLands => WreckLands,
            _ => null
        };
    }
}
