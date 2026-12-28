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
using NexusClash.Simulation.Economy;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Orders;
using NexusClash.World;
using NexusClash.World.Stakes;

namespace NexusClash.Player;

/// <summary>
/// Schemes from the local player: one picked from the pocket waits for a left-click on what it is for, a building, a stake, a place, a Good in the Market or a Side, until a right-click or Esc puts it back, and a left-click on a Tell looks
/// into it. A Scheme is the Seat's own, whichever of its Sides the player gives Orders for now.
/// </summary>
public sealed partial class HumanPlayerInput
{
    private (Vector2I Place, long Second)? _tollAsked;
    private string _tollHint = string.Empty;

    /// <summary>The Scheme waiting for its target; null when none is.</summary>
    public DefinitionId? AimedScheme { get; private set; }

    /// <summary>Raised when <see cref="AimedScheme"/> changes, or a Relic is picked.</summary>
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
        bool waited = AimedScheme != null || !AimedRelic.IsNone;
        AimedRelic = default;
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
        _ = PlayerWorldPicking.TryRaycastWorld(_mainCamera, screenPos, out Node? hit, out Vector3 point);
        return WhyNoSchemeTarget(hit, point) is string refusal
            ? $"{name}: {char.ToLowerInvariant(refusal[0])}{refusal[1..]}"
            : $"Left-click to use {name} here{TollHintAt(scheme, point)}";
    }

    /// <summary>Whose Freight would pay at a gate at <paramref name="point"/>; empty for a Scheme that takes no toll.</summary>
    private string TollHintAt(DefinitionId scheme, Vector3 point)
    {
        if (MatchConfig.FindCard(scheme)?.Effects.OfType<TollFreightDefinition>().FirstOrDefault() is not TollFreightDefinition toll
            || ActiveMatch is not { ControlledSeat: SideId player, LastView: MatchView view, Definitions: MatchDefinitions definitions } match)
        {
            return string.Empty;
        }

        // It takes a search over the ground, so the answer is kept for a second while the pointer stays there.
        const float Step = 0.5f;
        (Vector2I Place, long Second) asked = ((Vector2I)(new Vector2(point.X, point.Z) / Step).Round(), view.Tick / TickRate.TicksPerSecond);
        if (_tollAsked != asked)
        {
            _tollAsked = asked;
            (int own, int others) = LandPreview.FreightPassing(view, definitions, match.StartSettings(), player, point.ToNumerics(), toll.Width);
            _tollHint = own + others == 0 ? ": no Freight you know of passes" : $": Freight from {others} building{(others == 1 ? string.Empty : "s")} of others and {own} of yours passes";
        }

        return _tollHint;
    }

    /// <summary>What a left-click on a Tell at <paramref name="screenPos"/> would do, and who can end what it belongs to; empty when there is none to look into.</summary>
    public string TellHintAt(Vector2 screenPos)
    {
        if (IsSpectating || !PlayerWorldPicking.TryRaycastWorld(_mainCamera, screenPos, out Node? hit, out _, passesDeposits: true) || PlayerWorldPicking.FindAncestor<CardProp>(hit) is not { Tell: { Victim: not null } tell })
        {
            return string.Empty;
        }

        string answer = MatchConfig.FindCard(tell.Scheme)?.Effects.OfType<EndWhenReadDefinition>().FirstOrDefault() is EndWhenReadDefinition read
            ? $". A Worker who stands here for {read.WorkerSeconds} s ends it" : string.Empty;
        return $"Left-click to find out who is behind this{answer}";
    }

    /// <summary>Plays the picked Scheme on what the player clicked, <paramref name="hit"/> or the <paramref name="ground"/> there. When that is no target for it, says why and keeps it picked.</summary>
    public void ConfirmScheme(Node? hit, Vector2 screenPos, Vector3? ground = null)
    {
        if (AimedScheme is not DefinitionId scheme || ActiveMatch is not { ControlledSeat: SideId player } match)
        {
            PutSchemeBack();
            return;
        }

        if (WhyNoSchemeTarget(hit, ground) is string refusal)
        {
            OrderRefusedAtCursor?.Invoke(refusal, screenPos);
            return;
        }

        var building = PlayerWorldPicking.FindAncestor<SideEntity>(hit) as Building;
        Play(match, MatchConfig.FindCard(scheme)?.Target switch
        {
            CardTargetKind.RivalSide or CardTargetKind.AnySide => MatchOrder.PlaySchemeOnSide(player, scheme, match.OwnerOf(building!.Side)),
            CardTargetKind.Ground => MatchOrder.PlaySchemeOnGround(player, scheme, ground!.Value.ToNumerics()),
            _ => MatchOrder.PlayScheme(player, scheme, building?.Id ?? PlayerWorldPicking.FindAncestor<ClaimStake>(hit)!.Shown.Id),
        });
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

    /// <summary>Whether the picked Scheme or Relic waits for a Good.</summary>
    public bool AimsAtAGood => (AimedScheme is DefinitionId scheme && MatchConfig.FindCard(scheme)?.Target == CardTargetKind.Good) || (RelicInHand() is { } relic && IsForGood(relic));

    /// <summary>Whether the picked Scheme waits for a Side.</summary>
    public bool AimsAtASide => AimedScheme is DefinitionId scheme && MatchConfig.FindCard(scheme)?.Target is CardTargetKind.RivalSide or CardTargetKind.AnySide;

    /// <summary>Plays the picked Scheme on <paramref name="side"/>; false when none waits for a Side.</summary>
    public bool ConfirmSchemeOnSide(SideId side)
    {
        if (AimedScheme is not DefinitionId scheme || !AimsAtASide || ActiveMatch is not { ControlledSeat: SideId player } match)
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

    private string? WhyNoSchemeTargetAt(Vector2 screenPos) =>
        WhyNoSchemeTarget(PlayerWorldPicking.TryRaycastWorld(_mainCamera, screenPos, out Node? hit, out Vector3 point) ? hit : null, point);

    /// <summary>What is wrong with <paramref name="hit"/>, or the <paramref name="ground"/> there, as a target of the picked Scheme, as far as the player can see; the match checks the rest.</summary>
    private string? WhyNoSchemeTarget(Node? hit, Vector3? ground)
    {
        if (AimedScheme is not DefinitionId scheme || MatchConfig.FindCard(scheme) is not CardDefinition card || ActiveMatch is not { ControlledSeat: SideId player } match)
        {
            return null;
        }

        Building? building = PlayerWorldPicking.FindAncestor<SideEntity>(hit) is Building { IsAlive: true } found && found.Side != SideId.Neutral ? found : null;
        bool isRival = building != null && !MatchController.AreAllied(match, building.Side, player);
        bool needsWork = Array.Exists(card.Effects, effect => effect.ToRecord().NeedsWork);
        return card.Target switch
        {
            CardTargetKind.Good => KeyText.Fill("Pick a Good in the Market ({key:toggle_market})"),
            CardTargetKind.RivalSide => isRival ? null : KeyText.Fill("Pick a rival, here or in the Sides panel ({key:toggle_rivals})"),
            CardTargetKind.AnySide => building != null ? null : KeyText.Fill("Pick a Side, here or in the Sides panel ({key:toggle_rivals})"),
            CardTargetKind.Ground => hit != null && ground != null ? null : "Pick a place on the ground",
            CardTargetKind.RivalPlace => (isRival && building!.IsUnderConstruction) || (PlayerWorldPicking.FindAncestor<ClaimStake>(hit) is ClaimStake stake && !MatchController.AreAllied(match, stake.Shown.Side, player))
                ? null : "Pick a stake or a Construction site of a rival",
            CardTargetKind.OwnBuilding when building == null || match.OwnerOf(building.Side) != player => "Pick a building of your own",
            CardTargetKind.RivalBuilding when !isRival => "Pick a building of a rival",
            _ => building!.IsUnderConstruction ? "Pick a finished building"
                : needsWork && !building.IsAutomaticFactory && !building.IsProductionBuilding ? "Pick a building that makes something"
                : null,
        };
    }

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
                bool isHit = PlayerWorldPicking.TryRaycastWorld(_mainCamera, click.Position, out Node? hit, out Vector3 point);
                ConfirmScheme(hit, click.Position, isHit ? point : null);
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
