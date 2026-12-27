using Godot;

namespace NexusClash.App;

/// <summary>How loud everything is.</summary>
public sealed partial class GameSettings
{
    private readonly NumberSetting _masterVolume = new("master_volume", 0.8f, 0f, 1f);
    private readonly NumberSetting _musicVolume = new("music_volume", 1f, 0f, 1f);
    private readonly NumberSetting _effectsVolume = new("effects_volume", 1f, 0f, 1f);
    private readonly NumberSetting _interfaceVolume = new("interface_volume", 1f, 0f, 1f);
    private readonly SwitchSetting _muteInBackground = new("mute_in_background", false);
    private bool _isInBackground;

    public NumberSetting MasterVolume => Loaded(_masterVolume);
    public NumberSetting MusicVolume => Loaded(_musicVolume);
    public NumberSetting EffectsVolume => Loaded(_effectsVolume);
    public NumberSetting InterfaceVolume => Loaded(_interfaceVolume);

    /// <summary>Whether the game is silent while another window has the focus.</summary>
    public SwitchSetting MuteInBackground => Loaded(_muteInBackground);

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut || what == NotificationApplicationFocusIn)
        {
            _isInBackground = what == NotificationApplicationFocusOut;
            ApplyMasterVolume();
        }
    }

    private void AddAudio()
    {
        Add(_masterVolume, ApplyMasterVolume);
        Add(_musicVolume, () => ApplyVolume(AudioBuses.Music, _musicVolume.Value));
        Add(_effectsVolume, () => ApplyVolume(AudioBuses.Effects, _effectsVolume.Value));
        Add(_interfaceVolume, () => ApplyVolume(AudioBuses.Interface, _interfaceVolume.Value));
        Add(_muteInBackground, ApplyMasterVolume);
    }

    private void ApplyMasterVolume() => ApplyVolume(AudioBuses.Master, _isInBackground && MuteInBackground.Value ? 0f : MasterVolume.Value);

    private static void ApplyVolume(StringName bus, float volume)
    {
        int index = AudioServer.GetBusIndex(bus);
        if (index < 0)
        {
            return;
        }

        bool isSilent = volume <= 0.0001f;
        AudioServer.SetBusMute(index, isSilent);
        if (!isSilent)
        {
            AudioServer.SetBusVolumeDb(index, Mathf.LinearToDb(volume));
        }
    }
}
