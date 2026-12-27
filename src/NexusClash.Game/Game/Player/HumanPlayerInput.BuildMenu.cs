using System;
using System.Collections.Generic;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Player;

/// <summary>Placing buildings by keyboard: the key of the build menu, the number of a page where the <see cref="BuildMenu"/> has pages, and the building's key.</summary>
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
    /// True when <paramref name="press"/> comes right after the key of the build menu, or a page's number after that, and is a key of the build menu. It has then opened that
    /// page or picked a building, and <paramref name="isUsed"/> tells whether that worked. Any other key closes the menu.
    /// </summary>
    private bool IsForBuildMenu(Binding press, MatchController match, out bool isUsed)
    {
        isUsed = false;
        if (!_isBuildMenuArmed)
        {
            return false;
        }

        // Only the very next key counts: a digit then picks a building instead of a Command group.
        _isBuildMenuArmed = false;
        int place = ControlBindings.Current.IndexIn(GameActions.PickBuilding, press);
        BuildMenu menu = match.Config.BuildMenuOf(match.LocalSide);
        if (menu.HasPages && _armedPage == null)
        {
            if (place < 0 || place >= menu.Pages.Count)
            {
                return false;
            }

            _isBuildMenuArmed = true;
            _armedPage = place;
            BuildPageOpened?.Invoke(place);
            isUsed = true;
            return true;
        }

        IReadOnlyList<DefinitionId> buildings = menu.Pages[_armedPage ?? 0].Buildings;
        if (place < 0 || place >= buildings.Count)
        {
            return false;
        }

        isUsed = PickBuilding(buildings[place]);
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
