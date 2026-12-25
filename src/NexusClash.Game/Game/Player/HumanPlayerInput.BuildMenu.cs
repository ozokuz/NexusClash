using System;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Player;

/// <summary>Placing buildings by keyboard: B, the number of a page where the <see cref="BuildMenu"/> has pages, and the building's key.</summary>
public sealed partial class HumanPlayerInput
{
    private bool _isBuildMenuArmed;

    /// <summary>The page the next key picks from; null before one is named.</summary>
    private int? _armedPage;

    /// <summary>Raised when the player opens a page of the build menu by its number.</summary>
    public event Action<int>? BuildPageOpened;

    private bool ArmBuildMenu()
    {
        _isBuildMenuArmed = _placementController != null;
        _armedPage = null;
        return _isBuildMenuArmed;
    }

    /// <summary>
    /// True when <paramref name="key"/> comes right after B, or a page's number after that, and is a key of the build menu. It has then opened that
    /// page or picked a building, and <paramref name="isUsed"/> tells whether that worked. Any other key closes the menu.
    /// </summary>
    private bool IsForBuildMenu(Key key, MatchController match, out bool isUsed)
    {
        isUsed = false;
        if (!_isBuildMenuArmed)
        {
            return false;
        }

        // Only the very next key counts: a digit then picks a building instead of a Command group.
        _isBuildMenuArmed = false;
        BuildMenu menu = match.Config.BuildMenuOf(match.LocalSide);
        if (menu.HasPages && _armedPage == null)
        {
            int page = ControlBindings.BuildPageForKey(key);
            if (page < 0 || page >= menu.Pages.Count)
            {
                return false;
            }

            _isBuildMenuArmed = true;
            _armedPage = page;
            BuildPageOpened?.Invoke(page);
            isUsed = true;
            return true;
        }

        if (!ControlBindings.TryGetBuildingForKey(key, menu.Pages[_armedPage ?? 0].Buildings, out DefinitionId building))
        {
            return false;
        }

        isUsed = PickBuilding(building);
        return true;
    }

    /// <summary>Starts placing <paramref name="type"/>, or cancels if it is already being placed.</summary>
    private bool PickBuilding(DefinitionId type)
    {
        if (_placementController == null)
        {
            return false;
        }

        CancelAim();
        bool wasPlacingThis = _placementController.IsPlacing && _placementController.ActiveBuildingType == type;
        _placementController.BeginPlacement(type);
        return wasPlacingThis ? !_placementController.IsPlacing : _placementController.IsPlacing;
    }
}
