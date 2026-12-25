using System;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Heroes;
using NexusClash.Match;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Orders;
using NexusClash.World;

namespace NexusClash.Player;

/// <summary>
/// The local player's Hero: H selects it, the ability keys and the selection panel's buttons use its
/// abilities, and one that needs a target is aimed first, until a left-click casts it or a
/// right-click or Esc puts it back.
/// </summary>
public sealed partial class HumanPlayerInput
{
    private ulong _lastHeroSelectMsec;
    private bool _hasSelectedHeroOnce;

    /// <summary>The ability waiting for its target; null when none is.</summary>
    public AbilitySlot? AimedAbility { get; private set; }

    /// <summary>Raised when <see cref="AimedAbility"/> changes.</summary>
    public event Action? AimedAbilityChanged;

    /// <summary>What the Hero with the aimed ability is and where it stands, for drawing the aim; null when nothing is aimed.</summary>
    public (UnitView Hero, AbilityDefinition Ability)? Aim =>
        AimedAbility is AbilitySlot slot && SelectedHero() is UnitView hero && AbilityOf(hero, slot) is AbilityDefinition ability ? (hero, ability) : null;

    /// <summary>
    /// Uses the selected Hero's ability in <paramref name="slot"/>: at once when it needs no target, else by
    /// aiming it. Using the aimed ability again puts it back. False when no Hero is selected or the ability is a Passive one.
    /// </summary>
    public bool UseAbility(AbilitySlot slot)
    {
        if (SelectedHero() is not UnitView hero || AbilityOf(hero, slot) is not { Kind: not AbilityKind.Passive } ability)
        {
            return false;
        }

        if (AimedAbility == slot)
        {
            CancelAim();
            return true;
        }

        if (RefusalToGiveOrders() is string refusal)
        {
            OrderRefused?.Invoke(refusal);
            return true;
        }

        float cooldown = hero.Detail?.Hero?.CooldownOf(slot) ?? 0f;
        if (cooldown > 0f)
        {
            OrderRefused?.Invoke($"{ability.DisplayName} is ready in {Mathf.CeilToInt(cooldown)} s");
            return true;
        }

        if (ability.Targeting == AbilityTargeting.Self)
        {
            CancelAim();
            Cast(hero, slot, Vector3.Zero, EntityId.None);
            return true;
        }

        _placementController?.TryCancelPlacement();
        SetRetrainJob(null);
        SetAim(slot);
        return true;
    }

    /// <summary>Puts the aimed ability back; false when none was aimed.</summary>
    public bool CancelAim()
    {
        if (AimedAbility == null)
        {
            return false;
        }

        SetAim(null);
        return true;
    }

    /// <summary>Casts the aimed ability at what is under <paramref name="screenPos"/>. When that is no target for it, says why and keeps aiming.</summary>
    public void ConfirmAimAt(Vector2 screenPos)
    {
        if (Aim is not var (_, ability))
        {
            CancelAim();
            return;
        }

        Building? building = null;
        Vector3 point = Vector3.Zero;
        if (ability.Targeting == AbilityTargeting.Building)
        {
            building = BuildingAt(screenPos);
        }
        else if (!TryAimPoint(screenPos, out point))
        {
            OrderRefusedAtCursor?.Invoke("Nothing there", screenPos);
            return;
        }

        ConfirmAim(building, point, screenPos);
    }

    /// <summary>What a left-click at <paramref name="screenPos"/> would do with the aimed ability; empty when none is aimed.</summary>
    public string AimHintAt(Vector2 screenPos)
    {
        if (Aim is not var (hero, ability))
        {
            return string.Empty;
        }

        Building? building = null;
        Vector3 point = Vector3.Zero;
        if (ability.Targeting == AbilityTargeting.Building)
        {
            building = BuildingAt(screenPos);
        }
        else if (!TryAimPoint(screenPos, out point))
        {
            return ability.DisplayName;
        }

        return WhyNoTarget(hero, ability, building, point) is string refusal
            ? $"{ability.DisplayName}: {char.ToLowerInvariant(refusal[0])}{refusal[1..]}"
            : $"Left-click to cast {ability.DisplayName}";
    }

    /// <summary>The building under the cursor at <paramref name="screenPos"/>.</summary>
    public Building? BuildingAt(Vector2 screenPos) =>
        PlayerWorldPicking.TryRaycastWorld(_mainCamera, screenPos, out Node? hit, out _) ? PlayerWorldPicking.FindAncestor<Building>(hit) : null;

    /// <summary>Where on the ground the aim points for the cursor at <paramref name="screenPos"/>.</summary>
    public bool TryAimPoint(Vector2 screenPos, out Vector3 point) =>
        PlayerWorldPicking.TryIntersectGround(_mainCamera, screenPos, ActiveMatch?.Map?.Terrain, out point);

    /// <summary>Casts the aimed ability at <paramref name="building"/> or <paramref name="point"/>, whichever it takes.</summary>
    public void ConfirmAim(Building? building, Vector3 point, Vector2 screenPos)
    {
        if (AimedAbility is not AbilitySlot slot || Aim is not var (hero, ability))
        {
            CancelAim();
            return;
        }

        if (WhyNoTarget(hero, ability, building, point) is string refusal)
        {
            OrderRefusedAtCursor?.Invoke(refusal, screenPos);
            return;
        }

        Cast(hero, slot, point, building?.Id ?? EntityId.None);
        CancelAim();
    }

    /// <summary>Brings the Side's dead Hero back at its own <paramref name="building"/> now, for what that costs; false when the player can't order that.</summary>
    public bool ReviveHeroForLocalPlayer(Building building)
    {
        if (RefusalToGiveOrders() != null || ActiveMatch is not MatchController match || building.Side != LocalSide)
        {
            return false;
        }

        UnitCommandService.ReviveHero(building, match);
        return true;
    }

    /// <summary>True when the selected Hero is the local player's own, so the ability keys are its.</summary>
    private bool HasSelectedHero => SelectedHero() != null;

    /// <summary>The local player's live Hero, when it is selected.</summary>
    private UnitView? SelectedHero()
    {
        if (ActiveMatch is not { LastView: MatchView view } || SelectableSide is not { } side
            || view.SideOf(side)?.Hero is not { IsAlive: true } hero || !view.TryGetUnit(hero.Unit, out UnitView unit))
        {
            return null;
        }

        foreach (EntityId id in _selection.SelectedUnitIds)
        {
            if (id == hero.Unit)
            {
                return unit;
            }
        }

        return null;
    }

    /// <summary>
    /// H: selects the Hero, or the building it is inside; a second press soon after also centers the
    /// camera on it. Shift+H adds it to the selection. Without a live Hero it says when one comes.
    /// </summary>
    private bool SelectHero(bool addToSelection, MatchController match)
    {
        if (match.LastView?.SideOf(match.LocalSide)?.Hero is not SideHeroView hero || !hero.IsAlive)
        {
            float seconds = match.LastView?.SideOf(match.LocalSide)?.Hero?.RespawnSeconds ?? 0f;
            OrderRefused?.Invoke(seconds > 0f ? $"Your Hero can come back in {Mathf.CeilToInt(seconds)} s" : "You have no Hero");
            return true;
        }

        Vector3 position;
        if (!hero.Inside.IsNone)
        {
            if (!match.TryGetBuilding(hero.Inside, out Building? home))
            {
                return false;
            }

            position = home.GlobalPosition;
            if (!addToSelection)
            {
                _selection.SelectSingleBuilding(home);
            }
        }
        else
        {
            if (!match.TryGetUnit(hero.Unit, out Unit? unit))
            {
                return false;
            }

            position = unit.GlobalPosition;
            if (addToSelection)
            {
                _selection.AddUnits([unit]);
                return true;
            }

            _selection.SelectSingleUnit(unit);
        }

        ulong now = Time.GetTicksMsec();
        bool isDoubleTap = _hasSelectedHeroOnce && now - _lastHeroSelectMsec <= (ulong)(_doubleTapSeconds * 1000f);
        _hasSelectedHeroOnce = !isDoubleTap;
        _lastHeroSelectMsec = now;
        if (isDoubleTap && _mainCamera is RtsCameraController camera)
        {
            camera.CenterOn(position);
        }

        return true;
    }

    /// <summary>Takes a click or Esc while an ability is aimed; true when it used it.</summary>
    private bool HandleAimInput(InputEvent @event)
    {
        if (AimedAbility == null)
        {
            return false;
        }

        switch (@event)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click:
                ConfirmAimAt(click.Position);
                return true;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }:
            case InputEventKey { Pressed: true, Keycode: Key.Escape }:
                return CancelAim();
            default:
                return false;
        }
    }

    /// <summary>Puts the aimed ability back once it can't be cast: the Hero is gone or not selected, a building is being placed, or the match ended.</summary>
    private void KeepAimWhileItCanBeCast()
    {
        if (AimedAbility != null && (Aim == null || _placementController is { IsPlacing: true } || ActiveMatch is not { HasMatchEnded: false }))
        {
            CancelAim();
        }
    }

    private void SetAim(AbilitySlot? slot)
    {
        if (AimedAbility != slot)
        {
            AimedAbility = slot;
            AimedAbilityChanged?.Invoke();
        }
    }

    private AbilityDefinition? AbilityOf(UnitView hero, AbilitySlot slot) =>
        (ActiveMatch?.Config?.Units ?? UnitCatalog.Default).Find(hero.Definition)?.AbilityIn(slot);

    /// <summary>What is wrong with a target as far as the player can see; the match checks the rest.</summary>
    public string? WhyNoTarget(UnitView hero, AbilityDefinition ability, Building? building, Vector3 point)
    {
        Vector3 from = hero.Position.ToGodot();
        if (ability.Targeting == AbilityTargeting.Building)
        {
            if (building is not { IsAlive: true } || !MatchController.AreAllied(ActiveMatch, building.Side, LocalSide))
            {
                return "Pick a friendly building";
            }

            point = building.GetClosestEdgePoint(from);
        }

        bool isTooFar = ability.Targeting != AbilityTargeting.Direction
            && new Vector2(point.X - from.X, point.Z - from.Z).Length() > ability.CastRange;
        return isTooFar ? OrderRejectionText.OutOfCastRange : null;
    }

    private void Cast(UnitView hero, AbilitySlot slot, Vector3 point, EntityId target)
    {
        if (ActiveMatch is MatchController match)
        {
            UnitCommandService.CastAbility(hero, slot, point, target, match);
        }
    }
}
