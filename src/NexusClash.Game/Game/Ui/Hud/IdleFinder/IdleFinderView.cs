using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Definitions;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.IdleFinder;

/// <summary>
/// The Idle finder on the HUD, authored in idle_finder.tscn: how many of each Unit the
/// local Side's Faction has are Idle. Clicking a count selects those Units. The wounded who wait for somebody are counted beside them. Local UI only; hidden for Spectators.
/// </summary>
public sealed partial class IdleFinderView : Node
{
    [Export] private Control _root = null!;
    [Export] private Control _countRow = null!;
    [Export] private PackedScene _countScene = null!;
    [Export] private WoundedButton _wounded = null!;

    /// <summary>How often the counts are recomputed while the match runs.</summary>
    [Export] private float _refreshSeconds = 0.25f;

    private readonly Dictionary<DefinitionId, (UnitCountTile Tile, int Count)> _counts = [];
    private IReadOnlyList<UnitDefinition> _shownUnits = [];
    private MatchController? _match;
    private HumanPlayerInput? _input;
    private float _untilRefresh;

    public bool IsShown => _root.Visible;

    public WoundedButton Wounded => _wounded;

    /// <summary>The Units with a count, in order.</summary>
    public IReadOnlyList<UnitDefinition> ShownUnits => _shownUnits;

    public override void _Ready()
    {
        _root.Visible = false;
        ShowUnits(UnitCatalog.Default.All);
    }

    /// <summary>Gives each Unit of <paramref name="units"/> its count, in that order.</summary>
    private void ShowUnits(IReadOnlyList<UnitDefinition> units)
    {
        if (_shownUnits.SequenceEqual(units))
        {
            return;
        }

        _shownUnits = units;
        foreach ((UnitCountTile old, _) in _counts.Values)
        {
            _countRow.RemoveChild(old.Button);
            old.Button.QueueFree();
        }

        _counts.Clear();
        foreach (UnitDefinition unit in units)
        {
            var tile = UnitCountTile.Create(_countScene, _countRow, "Idle", unit);
            UiKit.AddTooltip(tile.Button, () => TooltipFor(unit));
            tile.Picked += OnTilePicked;
            _counts[unit.DefinitionId] = (tile, 0);
        }
    }

    private static TooltipContent TooltipFor(UnitDefinition unit)
    {
        string hotkey = ControlBindings.Current.Label(GameActions.FindIdleUnits);
        string add = ControlBindings.Current.Label(GameActions.AddModifier);
        string all = add.Length > 0 ? $"; {add}+{hotkey} selects all" : string.Empty;
        string keys = hotkey.Length > 0 ? $" {hotkey} jumps to the next Idle Unit{all}." : string.Empty;
        return new TooltipContent { Title = $"Idle {unit.DisplayName}s", Hotkey = hotkey, Body = $"Click to select them.{keys}" };
    }

    /// <summary>Counts the Idle Units of <paramref name="boundMatch"/>'s local Side; clicks select through <paramref name="playerInput"/>.</summary>
    public void Bind(MatchController? boundMatch, HumanPlayerInput? playerInput)
    {
        _match = boundMatch;
        _input = playerInput;
        Refresh();
    }

    public int IdleCount(DefinitionId type) => _counts[type].Count;

    public string CountText(DefinitionId type) => _counts[type].Tile.CountText;

    public UiButton Button(DefinitionId type) => _counts[type].Tile.Button;

    public override void _Process(double delta)
    {
        _untilRefresh -= (float)delta;
        if (_untilRefresh > 0f)
        {
            return;
        }

        Refresh();
    }

    /// <summary>Recounts the Idle Units now.</summary>
    public void Refresh()
    {
        _untilRefresh = _refreshSeconds;
        bool shown = _match != null && _input != null && _match.IsInitialized && !_match.IsSpectating && !_match.HasMatchEnded;
        UiKit.SetActive(_root, shown);
        if (!shown)
        {
            return;
        }

        _wounded.ShowFor(_match!);
        ShowUnits([.. _match!.Config.UnitsOf(_match.LocalSide).Where(unit => !unit.IsHero)]);
        foreach (UnitDefinition unit in _shownUnits)
        {
            DefinitionId type = unit.DefinitionId;
            SetCount(type, IdleUnits.Count(_match, _match.LocalSide, type));
        }
    }

    private void OnTilePicked(string unitId) => _input?.SelectIdleUnits(new DefinitionId(unitId), _match);

    private void SetCount(DefinitionId type, int count)
    {
        UnitCountTile tile = _counts[type].Tile;
        _counts[type] = (tile, count);
        tile.SetCount(count.ToString());
        tile.Button.Disabled = count == 0;
    }
}
