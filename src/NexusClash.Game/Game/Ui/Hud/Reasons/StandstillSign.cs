using System;
using Godot;
using NexusClash.Data;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Reasons;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Reasons;

/// <summary>
/// The one sign over a building that stands still, authored in standstill_sign.tscn: a mark, with the Good its first reason is about. Amber while somebody
/// has to do something, grey for what the player wanted or what goes on elsewhere.
/// </summary>
public sealed partial class StandstillSign : Button
{
    [Export] private TextureRect _icon = null!;
    [Export] private Label _mark = null!;
    [Export] private Texture2D _nobody = null!;
    [Export] private Texture2D _paused = null!;

    private ReasonStep? _shown;
    private StandstillWeight? _shownWeight;

    public event Action<EntityId>? Picked;

    public EntityId Building { get; private set; }

    /// <summary>Where on the ground its building stands.</summary>
    public Vector3 Ground { get; private set; }

    /// <summary>
    /// True for a building that gets a sign: whatever else would say that it stands still stays away then. One that an enemy Hero takes
    /// apart and one that is frozen shut get none, as the icon that says so is more urgent.
    /// </summary>
    public static bool IsFor(BuildingView building) => !building.IsRemembered && (building.Conditions & (BuildingConditionFlags.Stripped | BuildingConditionFlags.Frozen)) == 0 && building.Detail?.Standstill is { Weight: not StandstillWeight.Passing };

    public void ShowFor(BuildingView building, Vector3 ground, MatchGoods goods)
    {
        Standstill why = building.Detail!.Standstill!;
        (Building, Ground) = (building.Id, ground);
        if (_shownWeight != why.Weight)
        {
            _shownWeight = why.Weight;
            bool isStuck = why.Weight == StandstillWeight.Stuck;
            ThemeTypeVariation = isStuck ? UiStyles.HudAlarmButton : UiStyles.HudSmallButton;
            _mark.ThemeTypeVariation = (isStuck ? UiTextStyle.SmallBold : UiTextStyle.SmallBoldOnButton).Variation;
        }

        if (_shown == why.Steps[0])
        {
            return;
        }

        _shown = why.Steps[0];
        bool isPaused = _shown.Kind == ReasonKind.Paused;
        _icon.Texture = _shown.Good is DefinitionId good ? goods.GetIcon(good)
            : isPaused ? _paused
            : _shown.Kind is ReasonKind.NoCrew or ReasonKind.NobodyBuilds or ReasonKind.NobodyGathers ? _nobody
            : null;
        UiKit.SetText(_mark, _shown.Kind == ReasonKind.OutTrayFull ? "full" : isPaused ? string.Empty : "!");
        UiKit.SetActive(_icon, _icon.Texture != null);
        UiKit.SetActive(_mark, _mark.Text.Length > 0);
        CustomMinimumSize = new Vector2(_icon.GetParent<Control>().GetCombinedMinimumSize().X + 12f, CustomMinimumSize.Y);
        Size = CustomMinimumSize;
    }

    /// <summary>Connected to its own click.</summary>
    public void OnPressed() => Picked?.Invoke(Building);
}
