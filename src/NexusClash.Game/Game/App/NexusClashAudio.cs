using System;
using System.Collections.Generic;
using Godot;

namespace NexusClash.App;

/// <summary>
/// Plays the short sound effects for each <see cref="AudioCue"/> (UI clicks, gathering,
/// construction, shots, hits, distinct victory/defeat stings, Error buzz, Alert chime)
/// from the editor-authored <see cref="AudioCueLibrary"/>, with per-cue rate limits.
/// </summary>
public sealed partial class NexusClashAudio : Node
{
    public const string AutoloadName = "NexusClashAudio";
    public const string LibraryPath = "res://Game/App/Audio/audio_cues.tres";
    private const int CueCount = 9;
    private const int PlayerPoolSize = 8;
    public const float ErrorMinInterval = 0.3f;
    public const float AlertMinInterval = 10f;

    private AudioStreamPlayer[]? speakers;
    private int nextSpeakerIndex;
    private AudioStream?[]? clips;
    private float libraryVolumeDb;
    private readonly float[] lastPlayTimes = new float[CueCount];
    private readonly Dictionary<AudioCue, int> playCounts = new(CueCount);

    private Func<float>? clock;

    public event Action<AudioCue>? CuePlayed;

    /// <summary>
    /// Replaces the unscaled-time clock used for rate limits (tests step it by hand).
    /// Null restores wall-clock unscaled seconds via Time.GetTicksMsec().
    /// </summary>
    public void SetClockForTesting(Func<float>? testClock)
    {
        clock = testClock;
    }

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
        if (index < 0 || index >= CueCount)
        {
            return;
        }

        float now = clock != null ? clock() : (float)(Time.GetTicksMsec() / 1000.0);
        float minInterval = GetMinimumInterval(cue);
        if (minInterval > 0f && now - lastPlayTimes[index] < minInterval)
        {
            return;
        }

        lastPlayTimes[index] = now;
        playCounts[cue] = GetPlayCount(cue) + 1;

        if (speakers != null && clips != null && clips[index] != null && IsInsideTree())
        {
            AudioStreamPlayer player = speakers[nextSpeakerIndex];
            nextSpeakerIndex = (nextSpeakerIndex + 1) % speakers.Length;
            if (player != null && GodotObject.IsInstanceValid(player))
            {
                float clamped = Mathf.Clamp(volumeScale, 0.0001f, 1f);
                player.VolumeDb = Mathf.LinearToDb(clamped) + libraryVolumeDb;
                player.Stream = clips[index];
                player.Play();
            }
        }

        CuePlayed?.Invoke(cue);
    }

    public int GetPlayCount(AudioCue cue)
    {
        return playCounts.TryGetValue(cue, out int count) ? count : 0;
    }

    public void ResetPlayCounts()
    {
        playCounts.Clear();
        for (int i = 0; i < lastPlayTimes.Length; i++)
        {
            lastPlayTimes[i] = float.NegativeInfinity;
        }
    }

    public AudioStream? GetClip(AudioCue cue)
    {
        InitializeAudio();
        int index = (int)cue;
        return clips != null && index >= 0 && index < clips.Length ? clips[index] : null;
    }

    private void InitializeAudio()
    {
        if (speakers == null)
        {
            speakers = new AudioStreamPlayer[PlayerPoolSize];
            for (int i = 0; i < PlayerPoolSize; i++)
            {
                AudioStreamPlayer player = new()
                {
                    Name = $"Speaker_{i}",
                    Bus = "Master",
                    ProcessMode = ProcessModeEnum.Always
                };
                AddChild(player);
                speakers[i] = player;
            }
        }

        if (clips == null)
        {
            AudioCueLibrary? library = ResourceLoader.Load<AudioCueLibrary>(LibraryPath);
            if (library == null)
            {
                GD.PushError($"Failed to load AudioCueLibrary at {LibraryPath}.");
            }

            libraryVolumeDb = library?.VolumeDb ?? 0f;
            clips = new AudioStream?[CueCount];
            for (int i = 0; i < CueCount; i++)
            {
                clips[i] = library?.Get((AudioCue)i);
            }

            for (int i = 0; i < lastPlayTimes.Length; i++)
            {
                lastPlayTimes[i] = float.NegativeInfinity;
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
            _ => 0f
        };
    }
}
