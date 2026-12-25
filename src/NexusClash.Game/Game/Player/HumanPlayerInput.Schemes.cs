using System;
using System.Linq;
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
/// Schemes from the local player: one picked from the pocket waits for a left-click on what it is for, a building, a Good in the Market or a rival, until a right-click or Esc puts it back, and a left-click on a Tell looks
/// into it. A Scheme is the Seat's own, whichever of its Sides the player gives Orders for now.
/// </summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>The Scheme waiting for its target; null when none is.</summary>
    public DefinitionId? AimedScheme { get; private set; }

    /// <summary>Raised when <see cref="AimedScheme"/> changes.</summary>
    public event Action? AimedSchemeChanged;

    /// <summary>Picks <paramref name="scheme"/> to be played on the next target clicked; picking it again puts it back. One for the player's own Side has nothing to pick and is played at once.</summary>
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

        if (MatchConfig.FindCard(scheme)?.Target == CardTargetKind.OwnSide && ActiveMatch is { ControlledSeat: SideId player } match)
        {
            PutSchemeBack();
            Play(match, MatchOrder.PlaySchemeOnSide(player, scheme, player));
            return;
        }

        CancelAim();
        ReadyForAim();
        SetScheme(scheme);
    }

    /// <summary>Puts the Scheme that waits for its target back; false when none did.</summary>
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
        !IsSpectating && PlayerWorldPicking.TryRaycastWorld(_mainCamera, screenPos, out Node? hit, out _) && PlayerWorldPicking.FindAncestor<CardProp>(hit) is { Tell.Victim: not null }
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

        Play(match, MatchConfig.FindCard(scheme)?.Target == CardTargetKind.RivalSide
            ? MatchOrder.PlaySchemeOnSide(player, scheme, match.OwnerOf(building!.Side))
            : MatchOrder.PlayScheme(player, scheme, building!.Id));
        PutSchemeBack();
    }

    /// <summary>Plays the picked Scheme on <paramref name="good"/> of the Market; false when none waits for a Good, so the click means something else.</summary>
    public bool ConfirmSchemeOnGood(DefinitionId good)
    {
        if (AimedScheme is not DefinitionId scheme || MatchConfig.FindCard(scheme)?.Target != CardTargetKind.Good
            || ActiveMatch is not { ControlledSeat: SideId player, LastView.Market: MarketView market } match)
        {
            return false;
        }

        Play(match, MatchOrder.PlaySchemeOnGood(player, scheme, market.Goods.Select(each => each.Good).ToList().IndexOf(good)));
        PutSchemeBack();
        return true;
    }

    /// <summary>Plays the picked Scheme on <paramref name="side"/>; false when none waits for a Side.</summary>
    public bool ConfirmSchemeOnSide(SideId side)
    {
        if (AimedScheme is not DefinitionId scheme || MatchConfig.FindCard(scheme)?.Target != CardTargetKind.RivalSide || ActiveMatch is not { ControlledSeat: SideId player } match)
        {
            return false;
        }

        Play(match, MatchOrder.PlaySchemeOnSide(player, scheme, side));
        PutSchemeBack();
        return true;
    }

    private static void Play(MatchController match, MatchOrder order) =>
        match.Submit(order, outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));

    /// <summary>Takes a click on <paramref name="hit"/> as a look into the Tell there; false when it is none, so the click means something else.</summary>
    public bool TryClickTell(Node? hit)
    {
        if (PlayerWorldPicking.FindAncestor<CardProp>(hit) is not { Tell: { Victim: SideId victim } tell } || RefusalToGiveOrders() != null || ActiveMatch is not MatchController match)
        {
            return false;
        }

        match.Submit(MatchOrder.ExposeScheme(victim, tell.Id), outcome => match.ReportRefusal(OrderRejectionText.Format(outcome)));
        return true;
    }

    /// <summary>What is wrong with <paramref name="building"/> as a target of the picked Scheme, as far as the player can see; the match checks the rest.</summary>
    private string? WhyNoSchemeTarget(Building? building)
    {
        if (AimedScheme is not DefinitionId scheme || MatchConfig.FindCard(scheme) is not CardDefinition card || ActiveMatch is not { ControlledSeat: SideId player } match)
        {
            return null;
        }

        if (card.Target == CardTargetKind.Good)
        {
            return "Pick a Good in the Market";
        }

        if (card.Target == CardTargetKind.RivalSide)
        {
            return building is not { IsAlive: true } || building.Side == SideId.Neutral || MatchController.AreAllied(match, building.Side, player)
                ? "Pick a rival, here or in the list on the right" : null;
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

    /// <summary>Takes a click or Esc while a Scheme waits for its target; true when it used it.</summary>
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
