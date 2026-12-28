using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.App;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;
using NexusClash.World;

namespace NexusClash.Ui.Hud.Effects;

/// <summary>
/// The list of everything that affects the player's buildings now, authored in effects_list.tscn, with what is left of each. <see cref="BuildingEffects"/> says what may stand there: a Scheme that is still to be found does not.
/// It is the content of a panel and keeps up while that is closed, as the notices ask it what may be told. A Spectator has no buildings and so no list.
/// </summary>
public sealed partial class EffectsListView : Node
{
    /// <summary>What it says while nothing affects them.</summary>
    [Export] private Label _none = null!;
    [Export] private Container _list = null!;
    [Export] private PackedScene _rowScene = null!;

    private readonly List<EffectRow> _rows = [];
    private MatchController? _match;
    private (long Second, int Cards, int Buildings, SideId? Seat)? _shown;
    private IReadOnlyList<BuildingEffect> _effects = [];
    private (DefinitionId Source, int Next) _looked;

    /// <summary>Raised with the place to look at and the building there, or none.</summary>
    public event Action<Vector3, EntityId>? LookAsked;

    /// <summary>Whether anything can affect the player's buildings in this match.</summary>
    public bool HasEffects => _match != null && IsInstanceValid(_match) && _match is { ControlledSeat: not null, HasMatchEnded: false } && _match.Definitions?.ModeOrDefault(_match.Config.Mode).Economy != null;

    public IReadOnlyList<EffectRow> Rows => [.. _rows.Where(row => row.Visible)];

    /// <summary>True while the list shows <paramref name="card"/>, so that nothing else has to.</summary>
    public bool Lists(EntityId card) => _effects.Any(effect => effect.Cards.Contains(card));

    /// <summary>Shows what affects the player's buildings in <paramref name="match"/> from now on.</summary>
    public void Bind(MatchController? match)
    {
        _match = match;
        Refresh();
    }

    public override void _Process(double delta)
    {
        // The clocks count seconds, and to know whose Freight passes a gate takes a search over the ground.
        if (_match != null && IsInstanceValid(_match) && MomentOf(_match) != _shown)
        {
            Refresh();
        }
    }

    /// <summary>Works the list out from the newest view now.</summary>
    public void Refresh()
    {
        MatchController? match = _match != null && IsInstanceValid(_match) ? _match : null;
        _shown = match == null ? null : MomentOf(match);
        _effects = match is { LastView: MatchView view, Definitions: MatchDefinitions definitions, ControlledSeat: not null, HasMatchEnded: false }
            ? BuildingEffects.Of(view, definitions, match.StartSettings(), [.. view.Sides.Select(side => side.Side).Where(match.Controls)]) : [];
        for (int i = 0; i < Mathf.Max(_effects.Count, _rows.Count); i++)
        {
            if (i == _rows.Count)
            {
                EffectRow added = _rowScene.Instantiate<EffectRow>();
                _list.AddChild(added);
                _rows.Add(added);
            }

            UiKit.SetActive(_rows[i], i < _effects.Count);
            if (i < _effects.Count)
            {
                BuildingEffect effect = _effects[i];
                _rows[i].ShowEffect(EffectsText.Icon(effect), EffectsText.Name(effect, match!), EffectsText.Clock(effect),
                    EffectsText.Tooltip(effect, match!.LastView!.Shocks?.Current?.IsHard == true), () => Look(effect));
            }
        }

        UiKit.SetActive(_none, _effects.Count == 0);
    }

    private static (long, int, int, SideId?) MomentOf(MatchController match) =>
        match.LastView is MatchView view ? (view.Tick / TickRate.TicksPerSecond, view.Cards.Count, view.Buildings.Count, match.ControlledSeat) : default;

    /// <summary>Looks at <paramref name="effect"/>, and with each further click at the next building it is on.</summary>
    private void Look(BuildingEffect effect)
    {
        NexusClashAudio.PlayCue(this, AudioCue.UiClick);
        EntityId building = EntityId.None;
        Vector3 place = effect.Place.ToGodot();
        if (effect.Buildings.Count > 0)
        {
            int next = _looked.Source == effect.Source ? _looked.Next % effect.Buildings.Count : 0;
            _looked = (effect.Source, next + 1);
            building = effect.Buildings[next];
            if (_match?.LastView?.TryGetBuilding(building, out BuildingView view) == true)
            {
                place = view.Position.ToGodot();
            }
        }

        LookAsked?.Invoke(place, building);
    }
}
