using System;
using System.Collections.Generic;
using System.Linq;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;

namespace NexusClash.Player;

/// <summary>
/// Combat and building mode, which say what the number keys do: Command groups, or the buildings of the build bar. That is all the difference between them, and it is this
/// player's own: the match knows nothing of it. Where the <see cref="BuildMenu"/> has pages a number opens one first, which then stays open.
/// </summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>The mode, and the page that is open in it.</summary>
    public BuildKeys BuildKeys { get; private set; }

    /// <summary>What the number keys do for the build bar this moment: nothing while an ability asks for a choice, which takes them.</summary>
    public BuildKeys LiveBuildKeys => ChoosingAbility == null ? BuildKeys : default;

    /// <summary>Raised when <see cref="BuildKeys"/> changes.</summary>
    public event Action? BuildKeysChanged;

    /// <summary>Switches between combat and building mode. A building in hand goes back when building mode ends. False where the player can't build.</summary>
    public bool ToggleBuildingMode()
    {
        if (BuildKeys.IsBuilding)
        {
            _placementController?.TryCancelPlacement();
            SetBuildKeys(default);
            return true;
        }

        if (!CanBuild)
        {
            return false;
        }

        SetBuildKeys(new BuildKeys(true, null));
        return true;
    }

    /// <summary>In building mode, has the number keys pick from <paramref name="page"/> of the build menu.</summary>
    public void OpenBuildPage(int page)
    {
        if (BuildKeys.IsBuilding && ActiveMatch is MatchController match && match.Config.BuildMenuOf(match.LocalSide) is { HasPages: true } menu && page >= 0 && page < menu.Pages.Count)
        {
            SetBuildKeys(BuildKeys with { OpenPage = page });
        }
    }

    /// <summary>What Escape undoes before it opens the pause menu, one thing at a time: what is aimed, the building in hand, the open page, building mode. False when there is nothing.</summary>
    public bool StepBack()
    {
        if (AimedAnswer != null)
        {
            AimedAnswer = null;
            return true;
        }

        if (PutSchemeBack() || CancelAim() || _placementController?.TryCancelPlacement() == true || CloseBuildPage())
        {
            return true;
        }

        return BuildKeys.IsBuilding && ToggleBuildingMode();
    }

    private bool CanBuild => _placementController != null && ActiveMatch is { HasMatchEnded: false, IsSpectating: false, ControlledSide: not null } match
        && match.Config.BuildMenuOf(match.LocalSide).Pages.Any(page => page.Buildings.Count > 0);

    private bool CloseBuildPage()
    {
        if (BuildKeys.OpenPage == null)
        {
            return false;
        }

        SetBuildKeys(BuildKeys with { OpenPage = null });
        return true;
    }

    /// <summary>Ends building mode once the player can't build any more, as after a Defeat.</summary>
    private void KeepBuildingWhileItIsPossible()
    {
        if (BuildKeys.IsBuilding && !CanBuild)
        {
            SetBuildKeys(default);
        }
    }

    private void SetBuildKeys(BuildKeys keys)
    {
        if (BuildKeys != keys)
        {
            BuildKeys = keys;
            BuildKeysChanged?.Invoke();
        }
    }

    /// <summary>Opens the page in <paramref name="place"/> or picks the building there; false when there is none.</summary>
    private bool PickFromBuildBar(int place, MatchController match)
    {
        BuildMenu menu = match.Config.BuildMenuOf(match.LocalSide);
        int? open = menu.HasPages ? BuildKeys.OpenPage : 0;
        if (open is not int page || page >= menu.Pages.Count)
        {
            OpenBuildPage(place);
            return place < menu.Pages.Count;
        }

        IReadOnlyList<DefinitionId> buildings = menu.Pages[page].Buildings;
        return place < buildings.Count && PickBuilding(buildings[place]);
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
