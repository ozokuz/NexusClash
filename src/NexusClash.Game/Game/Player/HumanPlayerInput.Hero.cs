using System;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Units;
using NexusClash.Heroes;
using NexusClash.Heroes.Effects;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Orders;
using NexusClash.World;

namespace NexusClash.Player;

/// <summary>
/// The local player's Hero: <see cref="GameActions.SelectHero"/> selects it, the ability keys and the selection panel's buttons use its
/// abilities, and one that needs a target is aimed first, until a left-click casts it or a
/// right-click or Esc puts it back.
/// </summary>
public sealed partial class HumanPlayerInput
{
    private const string NothingThere = "Nothing there";

    private ulong _lastHeroSelectMsec;
    private bool _hasSelectedHeroOnce;

    /// <summary>The ability waiting for its target; null when none is.</summary>
    public AbilitySlot? AimedAbility { get; private set; }

    /// <summary>Raised when <see cref="AimedAbility"/> or <see cref="ChoosingAbility"/> changes.</summary>
    public event Action? AimedAbilityChanged;

    /// <summary>What the Hero with the aimed ability is and where it stands, for drawing the aim; null when nothing is aimed.</summary>
    public (UnitView Hero, AbilityDefinition Ability)? Aim =>
        AimedAbility is AbilitySlot slot && SelectedHero() is UnitView hero && AbilityOf(hero, slot) is AbilityDefinition ability ? (hero, ability) : null;

    /// <summary>
    /// Uses the selected Hero's ability in <paramref name="slot"/>: at once when it needs no target, else by
    /// aiming it; one with a choice asks for that first. Using the same ability again puts it back. False when no Hero is selected or the ability is a Passive one.
    /// </summary>
    public bool UseAbility(AbilitySlot slot) => UseAbility(slot, default);

    /// <summary>The same by <paramref name="press"/>, a key that may also cast it (<see cref="QuickCast"/>); none for a button of the HUD.</summary>
    private bool UseAbility(AbilitySlot slot, Binding press)
    {
        if (SelectedHero() is not UnitView hero || AbilityOf(hero, slot) is not { Kind: not AbilityKind.Passive } ability)
        {
            return false;
        }

        if (AimedAbility == slot || ChoosingAbility == slot)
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
        bool canSendOn = ActiveMatch is { LastView: { } view, Definitions: { } definitions } && view.CanSendOn(hero.Side, definitions.GetAbility(new DefinitionId(ability.Id)));
        if (cooldown > 0f && !canSendOn)
        {
            OrderRefused?.Invoke($"{ability.DisplayName} is ready in {Mathf.CeilToInt(cooldown)} s");
            return true;
        }

        if (ability.Effect is LeaveBodyDefinition leave && hero.Detail?.Hero is { GoodsToRebuild: > 0 and int missing })
        {
            OrderRefused?.Invoke($"{ability.DisplayName} needs {missing} more {GoodName(leave.Good)} first");
            return true;
        }

        if (ability.Choices.Length > 0)
        {
            if (ChoiceNamesOf(hero, ability).Count == 0)
            {
                OrderRefused?.Invoke(WhyNoOathToChange(hero.Side));
                return true;
            }

            ReadyForAim();
            SetAim(null, choosing: slot);
            return true;
        }

        CastOrAim(hero, slot, ability, choice: 0, press);
        return true;
    }

    private string WhyNoOathToChange(SideId side) =>
        ActiveMatch?.LastView?.SideOf(side)?.RuleStates.Any(static state => state.Status == OathStatus.Sworn) == true
            ? OrderRejectionText.OathAlreadyChanged
            : OrderRejectionText.NoOathToChange;

    /// <summary>Puts the ability that waits for its target or its choice back; false when none did.</summary>
    public bool CancelAim()
    {
        if (AimedAbility == null && ChoosingAbility == null)
        {
            return false;
        }

        SetAim(null);
        return true;
    }

    /// <summary>Casts an ability that needs no target, or aims one that does, once its <paramref name="choice"/> is made (0 for one without), by <paramref name="press"/> when that was a key.</summary>
    private void CastOrAim(UnitView hero, AbilitySlot slot, AbilityDefinition ability, int choice, Binding press)
    {
        if (ability.Targeting == AbilityTargeting.Self)
        {
            CancelAim();
            Cast(hero, slot, Vector3.Zero, EntityId.None, choice);
            return;
        }

        ReadyForAim();
        SetAim(slot, choice: choice);
        QuickCastBy(press, hero, slot);
    }

    private void ReadyForAim()
    {
        _placementController?.TryCancelPlacement();
        StopClearing();
        SetRetrainJob(null);
    }

    /// <summary>Casts the aimed ability at what is under <paramref name="screenPos"/>. When that is no target for it, says why and keeps aiming.</summary>
    public void ConfirmAimAt(Vector2 screenPos)
    {
        if (Aim is not var (_, ability))
        {
            CancelAim();
            return;
        }

        if (!TryAim(ability, screenPos, out ICastTarget? target, out Vector3 point))
        {
            OrderRefusedAtCursor?.Invoke(NothingThere, screenPos);
            return;
        }

        ConfirmAim(target, point, screenPos);
    }

    /// <summary>What a cast at <paramref name="screenPos"/> would do with the aimed ability; empty when none is aimed.</summary>
    public string AimHintAt(Vector2 screenPos)
    {
        if (Aim is not var (hero, ability))
        {
            return string.Empty;
        }

        if (!TryAim(ability, screenPos, out ICastTarget? target, out Vector3 point))
        {
            return ability.DisplayName;
        }

        return WhyNoTarget(hero, ability, target, point) is string refusal
            ? $"{ability.DisplayName}: {char.ToLowerInvariant(refusal[0])}{refusal[1..]}"
            : $"{CastWord} to cast {ability.DisplayName}";
    }

    /// <summary>Where on the ground the aim points for the cursor at <paramref name="screenPos"/>.</summary>
    public bool TryAimPoint(Vector2 screenPos, out Vector3 point) =>
        PlayerWorldPicking.TryIntersectGround(_mainCamera, screenPos, ActiveMatch?.Map?.Terrain, out point);

    /// <summary>Casts the aimed ability at <paramref name="target"/> or <paramref name="point"/>, whichever it takes.</summary>
    public void ConfirmAim(ICastTarget? target, Vector3 point, Vector2 screenPos)
    {
        if (AimedAbility is not AbilitySlot slot || Aim is not var (hero, ability))
        {
            CancelAim();
            return;
        }

        if (WhyNoTarget(hero, ability, target, point) is string refusal)
        {
            OrderRefusedAtCursor?.Invoke(refusal, screenPos);
            return;
        }

        Cast(hero, slot, point, target?.Id ?? EntityId.None, _aimedChoice);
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
    /// Selects the Hero, or the building it is inside; a second press soon after also centers the
    /// camera on it. With <paramref name="addToSelection"/> it joins the selection. Without a live Hero it says when one comes.
    /// </summary>
    private bool SelectHero(bool addToSelection, MatchController match)
    {
        if (match.LastView?.SideOf(match.LocalSide)?.Hero is not SideHeroView hero || !hero.IsAlive)
        {
            float seconds = match.LastView?.SideOf(match.LocalSide)?.Hero?.RespawnSeconds ?? 0f;
            OrderRefused?.Invoke(seconds > 0f ? $"Your Hero can come back in {Mathf.CeilToInt(seconds)} s" : "You have no Hero");
            return true;
        }

        if (hero.AwaySeconds > 0f)
        {
            OrderRefused?.Invoke($"Your Hero is back in {Mathf.CeilToInt(hero.AwaySeconds)} s");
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

    /// <summary>Takes a click or Esc while an ability waits for its target or its choice; true when it used it.</summary>
    private bool HandleAimInput(InputEvent @event)
    {
        if (AimedAbility == null && ChoosingAbility == null)
        {
            return false;
        }

        switch (@event)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } when ChoosingAbility != null:
                return CancelAim();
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

    /// <summary>Puts an ability that waits back once it can't be cast: the Hero is gone or not selected, its choices are, a building is being placed, a menu came over a key held to aim, or the match ended.</summary>
    private void KeepAimWhileItCanBeCast()
    {
        if ((AimedAbility ?? ChoosingAbility) is AbilitySlot slot && (SelectedHero() is not UnitView hero || AbilityOf(hero, slot) == null || (ChoosingAbility != null && OfferedChoiceNames.Count == 0) || _placementController is { IsPlacing: true } || IsHeldCastInterrupted || ActiveMatch is not { HasMatchEnded: false }))
        {
            CancelAim();
        }
    }

    private void SetAim(AbilitySlot? slot, AbilitySlot? choosing = null, int choice = 0)
    {
        if ((slot ?? choosing) != null)
        {
            PutSchemeBack();
            AimedAnswer = null;
        }

        _heldCast = default;
        _aimedChoice = choice;
        if (AimedAbility != slot || ChoosingAbility != choosing)
        {
            AimedAbility = slot;
            ChoosingAbility = choosing;
            AimedAbilityChanged?.Invoke();
        }
    }

    private AbilityDefinition? AbilityOf(UnitView hero, AbilitySlot slot)
    {
        MatchConfig? config = ActiveMatch?.Config;
        UnitDefinition? definition = DefinitionOf(hero);
        return definition == null || config == null ? definition?.AbilityIn(slot) : config.AbilityOf(definition, slot);
    }

    private string GoodName(string good) => (ActiveMatch?.Config?.Goods ?? MatchGoods.Shipped).GetDisplayName(new DefinitionId(good));

    private void Cast(UnitView hero, AbilitySlot slot, Vector3 point, EntityId target, int choice)
    {
        if (ActiveMatch is MatchController match)
        {
            UnitCommandService.CastAbility(hero, slot, point, target, choice, match);
        }
    }
}
