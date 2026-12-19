using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation.MapGeneration;

namespace NexusClash.Ui.Screens.Title;

/// <summary>
/// Map presets and Match presets in Match setup. Picking a preset applies it; any change that no
/// longer matches a preset shows "Custom (unsaved)". Save as… makes a custom preset, and saving a
/// Match preset while the Map settings are unsaved first asks for a Map preset. Rename… and Delete
/// work on the Host's own presets; deleting a Map preset that Match presets use warns that they will
/// use Standard instead. Map presets too small for four HQs are disabled in 2v2 and FFA-4, with the reason. The Guest sees only the Host's preset names, read-only.
/// </summary>
public sealed partial class MatchSetupPanel
{
    /// <summary>What the Guest's preset rows show when the Host's preset name is unknown.</summary>
    private const string UnknownPresetName = "—";

    [Export] private PresetRow _matchPresetRow = null!;
    [Export] private PresetRow _mapPresetRow = null!;
    [Export] private PresetNameDialog _nameDialog = null!;

    /// <summary>What the open name dialog will do with the name.</summary>
    private enum NamePrompt
    {
        None,
        SaveMap,
        SaveMapBeforeMatch,
        SaveMatch,
        RenameMap,
        RenameMatch,
    }

    private NamePrompt _namePrompt = NamePrompt.None;
    private (PresetKind Kind, string Name)? _pendingPresetDelete;
    private PresetLibrary _localPresets = PresetLibrary.BuiltIn;
    private MapGenerationRules? _mapRules;

    public PresetRow MatchPresetRow => _matchPresetRow;
    public PresetRow MapPresetRow => _mapPresetRow;
    /// <summary>The dialog asking for a preset's name when saving or renaming.</summary>
    public PresetNameDialog NameDialog => _nameDialog;
    public bool IsNameDialogOpen => _nameDialog.Visible;

    /// <summary>The built-in presets and the Host's own, stored on this machine.</summary>
    public PresetLibrary Presets => GameSettings.From(this)?.Presets ?? _localPresets;

    /// <summary>How a preset row shows <paramref name="name"/>: an unset name shows as <see cref="UnknownPresetName"/>.</summary>
    private static string PresetDisplayName(string name) => string.IsNullOrEmpty(name) ? UnknownPresetName : name;

    private void ConnectPresetControls()
    {
        _mapPresetRow.PresetChosen += OnMapPresetChosen;
        _matchPresetRow.PresetChosen += OnMatchPresetChosen;
        _mapPresetRow.SaveAsRequested += () => AskForName(NamePrompt.SaveMap);
        _matchPresetRow.SaveAsRequested += SaveMatchPresetAs;
        _mapPresetRow.RenameRequested += () => AskForName(NamePrompt.RenameMap);
        _matchPresetRow.RenameRequested += () => AskForName(NamePrompt.RenameMatch);
        _mapPresetRow.DeleteRequested += () => AskToDeletePreset(PresetKind.Map, Settings.MapPresetName);
        _matchPresetRow.DeleteRequested += () => AskToDeletePreset(PresetKind.Match, Settings.MatchPresetName);
        _nameDialog.SubmitRequested += SubmitName;
        _nameDialog.CancelRequested += DismissConfirm;
    }

    private void RefreshPresetRows()
    {
        if (IsGuestView)
        {
            string map = PresetDisplayName(Settings.MapPresetName);
            string match = PresetDisplayName(Settings.MatchPresetName);
            _mapPresetRow.Display([map], map, canEdit: false);
            _matchPresetRow.Display([match], match, canEdit: false);
            return;
        }

        PresetLibrary presets = Presets;
        _mapPresetRow.Display([.. presets.MapPresets.Select(p => p.Name)], Settings.MapPresetName,
            presets.CanEdit(PresetKind.Map, Settings.MapPresetName), MapPresetProblem);
        _matchPresetRow.Display([.. presets.MatchPresets.Select(p => p.Name)], Settings.MatchPresetName,
            presets.CanEdit(PresetKind.Match, Settings.MatchPresetName));
    }

    /// <summary>
    /// Why the Map preset <paramref name="name"/> can't be picked for the chosen Format (empty when it
    /// can): a Map too small for four HQs in 2v2 and FFA-4.
    /// </summary>
    private string MapPresetProblem(string name)
    {
        MapPreset? preset = Presets.FindMap(name);
        if (preset == null || _mapRules == null)
        {
            return string.Empty;
        }

        return (_mapRules with { Format = Settings.Format }).SizeProblem(preset.Map);
    }

    private void SetPresetControlsReadOnly(bool readOnly)
    {
        foreach (PresetRow row in new[] { _matchPresetRow, _mapPresetRow })
        {
            row.SetReadOnly(readOnly);
            row.ClearHighlight();
        }
    }

    private void HighlightPresetChanges(MatchSettings previous, MatchSettings received)
    {
        if (previous.MapPresetName != received.MapPresetName)
        {
            _mapPresetRow.Highlight();
        }

        if (previous.MatchPresetName != received.MatchPresetName)
        {
            _matchPresetRow.Highlight();
        }
    }

    private void OnMapPresetChosen(string name)
    {
        if (!IsGuestView && Presets.FindMap(name) != null)
        {
            Choose(Presets.ApplyMapPreset(Settings, name));
        }
    }

    private void OnMatchPresetChosen(string name)
    {
        if (!IsGuestView && Presets.FindMatch(name) != null)
        {
            Choose(Presets.ApplyMatchPreset(Settings, name));
        }
    }

    private void SaveMatchPresetAs()
    {
        // A Match preset names a Map preset, so unsaved Map settings are saved as one first.
        AskForName(Presets.FindMap(Settings.MapPresetName) == null ? NamePrompt.SaveMapBeforeMatch : NamePrompt.SaveMatch);
    }

    private void AskForName(NamePrompt prompt)
    {
        if (IsGuestView)
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _namePrompt = prompt;
        (string title, string body, string name, string verb) = prompt switch
        {
            NamePrompt.SaveMap => ("Save Map preset", "Saves the Map settings under a new name.", CopyName(Settings.MapPresetName), "Save"),
            NamePrompt.SaveMapBeforeMatch => ("Save a Map preset first",
                "A Match preset names the Map preset it uses. Name these Map settings, then the Match preset.", string.Empty, "Next"),
            NamePrompt.SaveMatch => ("Save Match preset",
                $"Saves Starting resources, Deposit yield, Hidden map and the Map preset \"{Settings.MapPresetName}\".",
                CopyName(Settings.MatchPresetName), "Save"),
            NamePrompt.RenameMap => ("Rename Map preset", "Match presets that use it follow the new name.", Settings.MapPresetName, "Rename"),
            _ => ("Rename Match preset", string.Empty, Settings.MatchPresetName, "Rename"),
        };
        _nameDialog.Open(title, body, name, verb);
    }

    private static string CopyName(string name)
    {
        if (name.Length == 0 || name == PresetLibrary.CustomName)
        {
            return string.Empty;
        }

        string copy = $"{name} copy";
        return copy.Length <= PresetLibrary.MaxNameLength ? copy : string.Empty;
    }

    private void SubmitName()
    {
        NamePrompt prompt = _namePrompt;
        if (prompt == NamePrompt.None || IsGuestView)
        {
            return;
        }

        PresetKind kind = prompt is NamePrompt.SaveMatch or NamePrompt.RenameMatch ? PresetKind.Match : PresetKind.Map;
        string? renaming = prompt switch
        {
            NamePrompt.RenameMap => Settings.MapPresetName,
            NamePrompt.RenameMatch => Settings.MatchPresetName,
            _ => null,
        };
        PresetLibrary presets = Presets;
        string problem = presets.NameProblem(kind, _nameDialog.EnteredName, renaming);
        if (problem.Length > 0)
        {
            _nameDialog.ShowProblem(problem);
            return;
        }

        string name = _nameDialog.EnteredName.Trim();
        DismissConfirm();
        switch (prompt)
        {
            case NamePrompt.SaveMap:
            case NamePrompt.SaveMapBeforeMatch:
                StorePresets(presets.SaveMap(name, Settings.Map));
                Choose(Settings with { MapPresetName = name });
                if (prompt == NamePrompt.SaveMapBeforeMatch)
                {
                    AskForName(NamePrompt.SaveMatch);
                }

                break;
            case NamePrompt.SaveMatch:
                StorePresets(presets.SaveMatch(name, Settings));
                Choose(Settings with { MatchPresetName = name });
                break;
            case NamePrompt.RenameMap:
                StorePresets(presets.RenameMap(renaming!, name));
                Choose(Settings with { MapPresetName = name });
                break;
            case NamePrompt.RenameMatch:
                StorePresets(presets.RenameMatch(renaming!, name));
                Choose(Settings with { MatchPresetName = name });
                break;
        }
    }

    private void AskToDeletePreset(PresetKind kind, string name)
    {
        if (IsGuestView || !Presets.CanEdit(kind, name))
        {
            return;
        }

        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        _pendingPresetDelete = (kind, name);
        string body = "This can't be undone.";
        if (kind == PresetKind.Map)
        {
            string[] users = [.. Presets.MatchPresetsUsing(name)];
            if (users.Length > 0)
            {
                string list = string.Join(", ", users.Select(u => $"\"{u}\""));
                body = $"The Match preset{(users.Length > 1 ? "s" : string.Empty)} {list} will use {Presets.Standard.Name} instead.";
            }
        }

        string kindName = kind == PresetKind.Map ? "Map" : "Match";
        _confirmDialog.Open($"Delete {kindName} preset \"{name}\"?", body, "Delete");
    }

    /// <summary>Deletes the preset awaiting confirmation; false when no preset delete is pending.</summary>
    private bool ConfirmPresetDelete()
    {
        if (_pendingPresetDelete is not { } pending)
        {
            return false;
        }

        DismissConfirm();
        PresetLibrary presets = Presets;
        StorePresets(pending.Kind == PresetKind.Map ? presets.DeleteMap(pending.Name) : presets.DeleteMatch(pending.Name));
        Choose(Settings);
        return true;
    }

    private void DismissPresetDialogs()
    {
        _pendingPresetDelete = null;
        _namePrompt = NamePrompt.None;
        _nameDialog.Visible = false;
    }

    private void StorePresets(PresetLibrary presets)
    {
        var settings = GameSettings.From(this);
        if (settings != null)
        {
            settings.SetPresets(presets);
        }
        else
        {
            _localPresets = presets;
        }
    }
}
