using System;
using Godot;
using NexusClash.Cards;
using NexusClash.Cards.Effects;
using NexusClash.Cards.Props;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Orders;

namespace NexusClash.Player;

/// <summary>
/// Schemes from the local player: one picked from the pocket waits for a left-click on a building, until a right-click or Esc puts it back, and a left-click on a Tell looks
/// into it. A Scheme is the Seat's own, whichever of its Sides the player gives Orders for now.
/// </summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>The Scheme waiting for its building; null when none is.</summary>
    public DefinitionId? AimedScheme { get; private set; }

    /// <summary>Raised when <see cref="AimedScheme"/> changes.</summary>
    public event Action? AimedSchemeChanged;

    /// <summary>Picks <paramref name="scheme"/> to be played on the next building clicked; picking it again puts it back.</summary>
    public void AimScheme(DefinitionId scheme)
    {
        if (AimedScheme == scheme)
        {
            PutSchemeBack();
            return;
        }

        if (RefusalToGiveOrders() is string refusal)
        {
            OrderRefused?.Invoke(refusal);
            return;
        }

        CancelAim();
        ReadyForAim();
        SetScheme(scheme);
    }

    /// <summary>Puts the Scheme that waits for its building back; false when none did.</summary>
    public bool PutSchemeBack()
    {
        bool waited = AimedScheme != null;
        SetScheme(null);
        return waited;
    }

    /// <summary>What a left-click at <paramref name="screenPos"/> would do with the picked Scheme; empty when none is.</summary>
    public string SchemeHintAt(Vector2 screenPos)
    {
        if (AimedScheme is not DefinitionId scheme)
        {
            return string.Empty;
        }

        string name = MatchConfig.GetCardDisplayName(scheme);
        return WhyNoSchemeTarget(BuildingAt(screenPos)) is string refusal
            ? $"{name}: {char.ToLowerInvariant(refusal[0])}{refusal[1..]}"
            : $"Left-click to use {name} here";
    }

    /// <summary>What a left-click on a Tell at <paramref name="screenPos"/> would do; empty when there is none to look into.</summary>
    public string TellHintAt(Vector2 screenPos) =>
        !IsSpectating && PlayerWorldPicking.TryRaycastWorld(_mainCamera, screenPos, out Node? hit, out _) && PlayerWorldPicking.FindAncestor<CardProp>(hit) is { Tell: not null }
            ? "Left-click to find out who is behind this" : string.Empty;

    /// <summary>Plays the picked Scheme on <paramref name="building"/>. When that is no target for it, says why and keeps it picked.</summary>
    public void ConfirmScheme(Building? building, Vector2 screenPos)
    {
        if (AimedScheme is not DefinitionId scheme || ActiveMatch is not { ControlledSeat: SideId player } match)
        {
            PutSchemeBack();
            return;
        }

        if (WhyNoSchemeTarget(building) is string refusal)
        {
            OrderRefusedAtCursor?.Invoke(refusal, screenPos);
            return;
        }

        match.Submit(MatchOrder.PlayScheme(player, scheme, building!.Id), outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));
        PutSchemeBack();
    }

    /// <summary>Takes a click on <paramref name="hit"/> as a look into the Tell there; false when it is none, so the click means something else.</summary>
    public bool TryClickTell(Node? hit)
    {
        if (PlayerWorldPicking.FindAncestor<CardProp>(hit) is not { Tell: TellView tell } || RefusalToGiveOrders() != null || ActiveMatch is not MatchController match)
        {
            return false;
        }

        match.Submit(MatchOrder.ExposeScheme(tell.Victim, tell.Id), outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));
        return true;
    }

    /// <summary>What is wrong with <paramref name="building"/> as a target of the picked Scheme, as far as the player can see; the match checks the rest.</summary>
    private string? WhyNoSchemeTarget(Building? building)
    {
        if (AimedScheme is not DefinitionId scheme || MatchConfig.FindCard(scheme) is not CardDefinition card || ActiveMatch is not { ControlledSeat: SideId player } match)
        {
            return null;
        }

        bool isOwn = card.Target == CardTargetKind.OwnBuilding;
        if (building is not { IsAlive: true } || building.Side == SideId.Neutral
            || (isOwn ? match.OwnerOf(building.Side) != player : MatchController.AreAllied(match, building.Side, player)))
        {
            return isOwn ? "Pick a building of your own" : "Pick a building of a rival";
        }

        bool needsWork = Array.Exists(card.Effects, effect => effect is StopWorkDefinition);
        return building.IsUnderConstruction ? "Pick a finished building"
            : needsWork && !building.IsAutomaticFactory && !building.IsProductionBuilding ? "Pick a building that makes something"
            : null;
    }

    private Building? BuildingAt(Vector2 screenPos) =>
        PlayerWorldPicking.TryRaycastWorld(_mainCamera, screenPos, out Node? hit, out _) ? PlayerWorldPicking.FindAncestor<SideEntity>(hit) as Building : null;

    /// <summary>Takes a click or Esc while a Scheme waits for its building; true when it used it.</summary>
    private bool HandleSchemeInput(InputEvent @event)
    {
        if (AimedScheme == null)
        {
            return false;
        }

        switch (@event)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click:
                ConfirmScheme(BuildingAt(click.Position), click.Position);
                return true;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }:
            case InputEventKey { Pressed: true, Keycode: Key.Escape }:
                return PutSchemeBack();
            default:
                return false;
        }
    }

    /// <summary>Puts a picked Scheme back once the player doesn't hold it any more, places a building or the match ended.</summary>
    private void KeepSchemeWhileItIsHeld()
    {
        if (AimedScheme is DefinitionId scheme && (_placementController is { IsPlacing: true } || ActiveMatch is not { HasMatchEnded: false, ControlledSeat: SideId player, LastView: MatchView view }
            || view.SideOf(player)?.Pocket is not PocketView pocket || !pocket.Held.Contains(scheme)))
        {
            PutSchemeBack();
        }
    }

    private void SetScheme(DefinitionId? scheme)
    {
        if (AimedScheme != scheme)
        {
            AimedScheme = scheme;
            AimedSchemeChanged?.Invoke();
        }
    }
}
