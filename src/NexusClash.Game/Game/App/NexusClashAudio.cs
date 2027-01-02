using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace NexusClash.App;

/// <summary>
/// Plays the short sound effects for each <see cref="AudioCue"/> (UI clicks, gathering,
/// construction, shots, hits, distinct victory/defeat stings, Error buzz, Alert chime, and what an economy brings)
/// from the editor-authored <see cref="AudioCueLibrary"/>, with per-cue rate limits.
/// </summary>
public sealed partial class NexusClashAudio : Node
{
    public const string AutoloadName = "NexusClashAudio";
    public const string LibraryPath = "res://Game/App/Audio/audio_cues.tres";
    /// <summary>Room for every number a cue can have; some of them may be free.</summary>
    private static readonly int _cueCount = (int)Enum.GetValues<AudioCue>().Max() + 1;
    private const int PlayerPoolSize = 8;
    public const float ErrorMinInterval = 0.3f;
    public const float AlertMinInterval = 10f;

    private AudioStreamPlayer[]? _speakers;
    private int _nextSpeakerIndex;
    private AudioStream?[]? _clips;
    private float _libraryVolumeDb;
    private readonly float[] _lastPlayTimes = new float[_cueCount];
    private readonly Dictionary<AudioCue, int> _playCounts = new(_cueCount);

    public event Action<AudioCue>? CuePlayed;

    /// <summary>
    /// The unscaled seconds cue rate limits are measured in; null (the default) is the engine's wall
    /// clock, Time.GetTicksMsec(). A host that steps time itself supplies its own.
    /// </summary>
    public Func<float>? Clock { get; set; }

    public override void _EnterTree()
    {
        ProcessMode = ProcessModeEnum.Always;
        InitializeAudio();
    }

    /// <summary>Resolves the app-lifetime NexusClashAudio autoload from the active SceneTree.</summary>
    public static NexusClashAudio? From(Node? context)
    {
        return AutoloadLookup.Find<NexusClashAudio>(context);
    }

    public static void PlayCue(Node? context, AudioCue cue, float volumeScale = 1f)
    {
        NexusClashAudio? audio = From(context);
        if (audio == null || !GodotObject.IsInstanceValid(audio))
        {
            return;
        }

        audio.Play(cue, volumeScale);
    }

    public void Play(AudioCue cue, float volumeScale = 1f)
    {
        InitializeAudio();

        int index = (int)cue;
        if (index < 0 || index >= _cueCount)
        {
            return;
        }

        float now = Clock != null ? Clock() : (float)(Time.GetTicksMsec() / 1000.0);
        float minInterval = GetMinimumInterval(cue);
        if (minInterval > 0f && now - _lastPlayTimes[index] < minInterval)
        {
            return;
        }

        _lastPlayTimes[index] = now;
        _playCounts[cue] = GetPlayCount(cue) + 1;

        if (_speakers != null && _clips != null && _clips[index] != null && IsInsideTree())
        {
            AudioStreamPlayer player = _speakers[_nextSpeakerIndex];
            _nextSpeakerIndex = (_nextSpeakerIndex + 1) % _speakers.Length;
            if (player != null && GodotObject.IsInstanceValid(player))
            {
                float clamped = Mathf.Clamp(volumeScale, 0.0001f, 1f);
                player.VolumeDb = Mathf.LinearToDb(clamped) + _libraryVolumeDb;
                player.Stream = _clips[index];
                player.Bus = AudioBuses.Of(cue);
                player.Play();
            }
        }

        CuePlayed?.Invoke(cue);
    }

    /// <summary>Stops every cue playing now (a Replay seek drops the sounds of the moment it left).</summary>
    public void StopAll()
    {
        foreach (AudioStreamPlayer speaker in _speakers ?? [])
        {
            speaker.Stop();
        }
    }

    public int GetPlayCount(AudioCue cue)
    {
        return _playCounts.TryGetValue(cue, out int count) ? count : 0;
    }

    public void ResetPlayCounts()
    {
        _playCounts.Clear();
        for (int i = 0; i < _lastPlayTimes.Length; i++)
        {
            _lastPlayTimes[i] = float.NegativeInfinity;
        }
    }

    public AudioStream? GetClip(AudioCue cue)
    {
        InitializeAudio();
        int index = (int)cue;
        return _clips != null && index >= 0 && index < _clips.Length ? _clips[index] : null;
    }

    private void InitializeAudio()
    {
        if (_speakers == null)
        {
            _speakers = new AudioStreamPlayer[PlayerPoolSize];
            for (int i = 0; i < PlayerPoolSize; i++)
            {
                AudioStreamPlayer player = new()
                {
                    Name = $"Speaker_{i}",
                    ProcessMode = ProcessModeEnum.Always
                };
                AddChild(player);
                _speakers[i] = player;
            }
        }

        if (_clips == null)
        {
            AudioCueLibrary? library = ResourceLoader.Load<AudioCueLibrary>(LibraryPath);
            if (library == null)
            {
                GD.PushError($"Failed to load AudioCueLibrary at {LibraryPath}.");
            }

            _libraryVolumeDb = library?.VolumeDb ?? 0f;
            _clips = new AudioStream?[_cueCount];
            for (int i = 0; i < _cueCount; i++)
            {
                _clips[i] = library?.Get((AudioCue)i);
            }

            for (int i = 0; i < _lastPlayTimes.Length; i++)
            {
                _lastPlayTimes[i] = float.NegativeInfinity;
            }
        }
    }

    private static float GetMinimumInterval(AudioCue cue)
    {
        return cue switch
        {
            AudioCue.Shoot => 0.045f,
            AudioCue.Hit => 0.055f,
            AudioCue.Gather => 0.10f,
            AudioCue.Error => ErrorMinInterval,
            AudioCue.Alert => AlertMinInterval,
            AudioCue.Sale => 0.25f,
            AudioCue.ShareBought => 1f,
            AudioCue.Scheme => 0.5f,
            AudioCue.Outbid => 0.5f,
            AudioCue.Thunder => 0.8f,
            AudioCue.WreckFalls or AudioCue.WreckLands => 0.3f,
            AudioCue.StormBell or AudioCue.AllClear or AudioCue.RivalTier or AudioCue.EventCall or AudioCue.EventOver or AudioCue.GroundStrike or AudioCue.TestBang
                or AudioCue.Rumour or AudioCue.GladeOpens or AudioCue.GladeWakes or AudioCue.ForbiddenOpens or AudioCue.Neighbours or AudioCue.RelicRings => 1f,
            _ => 0f
        };
    }
}
