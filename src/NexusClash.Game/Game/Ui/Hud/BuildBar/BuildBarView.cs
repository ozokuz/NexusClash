using System.Collections.Generic;
using System;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation;
using NexusClash.Systems.Construction;
using NexusClash.Simulation.Goods;
using NexusClash.Systems.Goods;
using NexusClash.Ui.Hud.Minimap;
using NexusClash.Ui.Hud.SelectionPanel;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.BuildBar;

/// <summary>
/// The build bar at the bottom of the HUD, authored in build_bar.tscn: one card per buildable
/// building in catalog order. The script binds affordability and the active placement to the
/// cards and keeps the bar clear of the minimap and the selection panel.
/// </summary>
public sealed partial class BuildBarView : Node
{
    public const float CardHeight = 98f;
    public const float BottomOffset = 14f;
    public const int Padding = 10;
    private const float ReservedLeft = MinimapView.ScreenMargin + MinimapView.PanelSize + 12f;
    public const float ReservedRight = SelectionPanelView.ScreenMargin + SelectionPanelView.PanelWidth + 12f;

    [Export] private UiPanel _panel = null!;
    [Export] private BuildCard[] _cards = [];

    private Func<GoodAmounts?> _availableProvider = () => null;

    /// <summary>Raised when the player clicks a card.</summary>
    public event Action<BuildingType>? BuildingPicked;

    public UiPanel Panel => _panel;
    public IReadOnlyList<BuildCard> Cards => _cards;
    public float TopEdge => BottomOffset + CardHeight + Padding * 2f;

    public BuildCard? CardFor(BuildingType type)
    {
        for (int i = 0; i < _cards.Length; i++)
        {
            if (_cards[i].Type == type)
            {
                return _cards[i];
            }
        }

        return null;
    }

    public override void _Ready()
    {
        foreach (BuildCard card in _cards)
        {
            card.Bind(() => _availableProvider());
        }

        Refresh(null, null, null);
        UpdateHorizontalPosition();
    }

    /// <summary>Connected to each BuildCard's Picked signal in build_bar.tscn.</summary>
    public void OnCardPicked(int buildingType) => BuildingPicked?.Invoke((BuildingType)buildingType);

    /// <summary>Sets where the cards read the Stockpile for tooltips.</summary>
    public void SetAvailableProvider(Func<GoodAmounts?> available)
    {
        _availableProvider = available;
    }

    public override void _Process(double delta)
    {
        UpdateHorizontalPosition();
    }

    public void UpdateHorizontalPosition()
    {
        if (!_panel.IsInsideTree())
        {
            return;
        }

        Viewport vp = _panel.GetViewport();
        float canvasWidth = vp != null ? vp.GetVisibleRect().Size.X : UiKit.ReferenceResolution.X;
        float halfCanvas = canvasWidth * 0.5f;
        float barWidth = _panel.CustomMinimumSize.X;
        float halfBar = barWidth * 0.5f;
        float centerX = Mathf.Min(0f, halfCanvas - ReservedRight - halfBar);
        centerX = Mathf.Max(centerX, -halfCanvas + ReservedLeft + halfBar);

        _panel.OffsetLeft = centerX - halfBar;
        _panel.OffsetRight = centerX + halfBar;
    }

    public void Refresh(GoodAmounts? available, MatchConfig? config, BuildingType? activeType)
    {
        MatchController? match = config != null ? MatchController.FindFor(_panel) : null;
        for (int i = 0; i < _cards.Length; i++)
        {
            BuildCard card = _cards[i];
            GoodAmounts cost = config != null ? config.GetBuildingCost(card.Type) : default;
            bool affordable = config == null || !available.HasValue
                || string.IsNullOrEmpty(GoodCatalog.FormatMissing(cost, available.Value));
            bool withinLimit = LimitWarning(match, card.Type) == null;
            card.Refresh(cost, available, affordable, activeType.HasValue && activeType.Value == card.Type, withinLimit);
        }
    }

    /// <summary>Why the local Side may not place another <paramref name="type"/> (e.g. two HQs already), or null.</summary>
    private static string? LimitWarning(MatchController? match, BuildingType type)
    {
        if (match == null || match.ControlledSide is not SideId side)
        {
            return null;
        }

        return BuildingPlacementService.IsAtBuildingLimit(match, side, type, out string message) ? message : null;
    }

    public static TooltipContent TooltipFor(BuildingType type, GoodAmounts? available, Node? context = null)
    {
        var match = MatchController.FindFor(context);
        MatchConfig? config = match != null ? match.Config : null;
        TooltipContent content = new()
        {
            Title = BuildingCatalog.GetDisplayName(type),
            Hotkey = ControlBindings.PickBuildingLabel(type),
            Body = BuildingCatalog.GetDescription(type)
        };

        if (config != null)
        {
            GoodAmounts cost = config.GetBuildingCost(type);
            content.Cost = cost;
            content.Available = available;
            if (available.HasValue)
            {
                string missing = GoodCatalog.FormatMissing(cost, available.Value, "more ");
                if (!string.IsNullOrEmpty(missing))
                {
                    content.Warning = $"Need {missing}";
                }
            }
        }

        if (LimitWarning(match, type) is string limit)
        {
            content.Warning = limit;
        }

        if (match != null && match.HasMatchEnded)
        {
            content.Warning = "The match has ended";
        }

        return content;
    }
}
