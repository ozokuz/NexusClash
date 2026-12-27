using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities;
using NexusClash.Entities.Buildings;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Factions.Rules;
using NexusClash.Heroes;
using NexusClash.Heroes.Effects;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Orders;
using NexusClash.World;

namespace NexusClash.Player;

/// <summary>
/// What an aimed ability can be cast on: the Unit, building or Deposit under the cursor, why it is
/// no target, and all that would do. An ability with a choice waits for that before it is aimed or cast.
/// </summary>
public sealed partial class HumanPlayerInput
{
    private int _aimedChoice;
    private Input.CursorShape _shownCursor = Input.CursorShape.Arrow;

    /// <summary>The ability waiting for the player's choice; null when none is.</summary>
    public AbilitySlot? ChoosingAbility { get; private set; }

    /// <summary>The ability whose choices the player is offered; null when none is.</summary>
    public AbilityDefinition? OfferedChoice =>
        ChoosingAbility is AbilitySlot slot && SelectedHero() is UnitView hero ? AbilityOf(hero, slot) : null;

    /// <summary>What the choices of <see cref="OfferedChoice"/> are called, in order; empty when none is offered.</summary>
    public IReadOnlyList<string> OfferedChoiceNames =>
        ChoosingAbility is AbilitySlot slot && SelectedHero() is UnitView hero && AbilityOf(hero, slot) is AbilityDefinition ability ? ChoiceNamesOf(hero, ability) : [];

    /// <summary>What the choices of <paramref name="ability"/> are called now: its own names, or for a changed Oath those the sworn one can be changed for.</summary>
    private IReadOnlyList<string> ChoiceNamesOf(UnitView hero, AbilityDefinition ability)
    {
        if (ability.Effect is not ChangeOathDefinition)
        {
            return [.. Enumerable.Range(1, ability.Choices.Length).Select(ability.ChoiceName)];
        }

        RuleDefinition? rule = ActiveMatch?.Config?.GetRule(hero.Side, OathsRecord.Rule);
        return [.. (hero.Detail?.Hero?.Choices ?? []).Select(oath => rule?.SubjectOf(oath)?.DisplayName ?? oath.Value)];
    }

    /// <summary>Makes choice <paramref name="number"/>, from 1, of the ability that asks for one, then casts or aims it; false when none asks or it offers no such choice.</summary>
    public bool Choose(int number) => Choose(number, default);

    private bool Choose(int number, Binding press)
    {
        if (ChoosingAbility is not AbilitySlot slot || SelectedHero() is not UnitView hero || AbilityOf(hero, slot) is not AbilityDefinition ability
            || number < 1 || number > ChoiceNamesOf(hero, ability).Count)
        {
            return false;
        }

        CastOrAim(hero, slot, ability, number, press);
        return true;
    }

    /// <summary>What <paramref name="ability"/> would be cast on with the cursor at <paramref name="screenPos"/>: the target there, null for none, or a point. False when it takes a point and none is there.</summary>
    public bool TryAim(AbilityDefinition ability, Vector2 screenPos, out Node3D? target, out Vector3 point)
    {
        target = null;
        point = Vector3.Zero;
        if (!ability.Targeting.NamesTarget())
        {
            if (ability.Effect is SwingToEdgeDefinition && Aim is var (hero, _) && BuildingInSightAt(screenPos) is Building building)
            {
                point = building.GetClosestEdgePoint(hero.Position.ToGodot());
                return true;
            }

            return TryAimPoint(screenPos, out point);
        }

        if (PlayerWorldPicking.TryRaycastWorld(_mainCamera, screenPos, out Node? hit, out _))
        {
            target = (Node3D?)PlayerWorldPicking.FindAncestor<SideEntity>(hit) ?? PlayerWorldPicking.FindAncestor<Deposit>(hit);
        }

        return true;
    }

    /// <summary>Everything <paramref name="ability"/> could be cast on now; empty for one that takes a point.</summary>
    public IEnumerable<Node3D> TargetsOf(UnitView hero, AbilityDefinition ability)
    {
        if (ActiveMatch is not MatchController match || !ability.Targeting.NamesTarget())
        {
            return [];
        }

        IEnumerable<Node3D> all = ability.Targeting switch
        {
            AbilityTargeting.Deposit => match.Deposits,
            AbilityTargeting.FriendlyUnit or AbilityTargeting.EnemyUnit => match.Owners.SelectMany(match.GetUnits),
            _ => match.Owners.SelectMany(match.GetBuildings),
        };
        return all.Where(target => WhyNoTarget(hero, ability, target, Vector3.Zero) == null);
    }

    /// <summary>What is wrong with a target as far as the player can see; the match checks the rest.</summary>
    public string? WhyNoTarget(UnitView hero, AbilityDefinition ability, Node3D? target, Vector3 point)
    {
        Vector3 from = hero.Position.ToGodot();
        if (ability.Targeting.NamesTarget())
        {
            if (WhyWrongKind(ability, target) is string refusal)
            {
                return refusal;
            }

            point = target switch
            {
                SideEntity entity => entity.GetClosestEdgePoint(from),
                Deposit deposit => deposit.GetClosestEdgePoint(from),
                _ => point,
            };
        }

        bool isTooFar = ability.Targeting != AbilityTargeting.Direction && ability.CastRange > 0f
            && new Vector2(point.X - from.X, point.Z - from.Z).Length() > ability.CastRange;
        if (isTooFar)
        {
            return OrderRejectionText.OutOfCastRange;
        }

        if (ability.Effect is SwingToEdgeDefinition swing && !HoldsRope(swing, point))
        {
            return OrderRejectionText.NothingToSwingTo;
        }

        return ability.Effect is FlyToPointDefinition && ActiveMatch?.FogOfWar?.IsVisibleToPlayer(point) == false ? OrderRejectionText.TargetNotVisible : null;
    }

    /// <summary>The pointer to show at <paramref name="screenPos"/>: a cross over what an aimed ability or Scheme can be used on, a barred one elsewhere, the usual one when none is aimed.</summary>
    public Input.CursorShape CursorAt(Vector2 screenPos) =>
        AimedAnswer != null ? Input.CursorShape.Cross
            : AimedScheme != null ? (WhyNoSchemeTargetAt(screenPos) == null ? Input.CursorShape.Cross : Input.CursorShape.Forbidden)
            : !AimedRelic.IsNone ? Input.CursorShape.Cross
            : Aim is not var (hero, ability) ? Input.CursorShape.Arrow
            : TryAim(ability, screenPos, out Node3D? target, out Vector3 point) && WhyNoTarget(hero, ability, target, point) == null ? Input.CursorShape.Cross
            : Input.CursorShape.Forbidden;

    private string? WhyWrongKind(AbilityDefinition ability, Node3D? target)
    {
        AbilityTargetLimits limits = ability.TargetLimits;
        switch (ability.Targeting)
        {
            case AbilityTargeting.FriendlyUnit:
                return target is not Unit { IsAlive: true } friend || !IsFriendly(friend, limits) ? "Pick a friendly Unit" : WhyNotUnit(friend, limits);
            case AbilityTargeting.EnemyUnit:
                return target is not Unit { IsAlive: true } enemy || !IsEnemyInSight(enemy) ? "Pick an enemy Unit" : WhyNotUnit(enemy, limits);
            case AbilityTargeting.EnemyBuilding:
                return target is not Building { IsAlive: true } hostile || !IsEnemyInSight(hostile) ? "Pick an enemy building in sight" : WhyNotBuilding(hostile, limits);
            case AbilityTargeting.Deposit:
                return target is Deposit { IsDepleted: false, PlayerVisibility: VisibilityState.Visible } ? null : "Pick a Deposit in sight";
            default:
                return target is not Building { IsAlive: true } own || !IsFriendly(own, limits) ? "Pick a friendly building" : WhyNotBuilding(own, limits);
        }
    }

    private static string? WhyNotUnit(Unit unit, AbilityTargetLimits limits) =>
        limits.HasFlag(AbilityTargetLimits.NoHeroes) && unit.Definition is { IsHero: true } ? OrderRejectionText.HeroNotAllowed : null;

    private string? WhyNotBuilding(Building building, AbilityTargetLimits limits) =>
        ActiveMatch?.Definitions is not MatchDefinitions definitions || definitions.Allows(limits, building.Type, building.IsUnderConstruction) ? null
            : limits.HasFlag(AbilityTargetLimits.OnlySites) ? "Pick a Construction site"
            : limits.HasFlag(AbilityTargetLimits.OnlyFinished) && building.IsUnderConstruction ? "Pick a finished building"
            : limits.HasFlag(AbilityTargetLimits.OnlyGoodsFactories) ? "Pick a building that makes Goods"
            : "That ability doesn't work on an HQ";

    /// <summary>True when a rope thrown at <paramref name="point"/> holds there, as far as the player can see: on a building in sight or a Cliff edge.</summary>
    private bool HoldsRope(SwingToEdgeDefinition swing, Vector3 point)
    {
        if (ActiveMatch is not MatchController match)
        {
            return false;
        }

        return match.SideIds.SelectMany(match.GetBuildings).Any(building => IsInSight(building) && IsNear(building, point, swing.EdgeReach))
            || match.Map?.Terrain.IsAtCliffEdge(point.ToNumerics(), swing.EdgeReach) == true;
    }

    private static bool IsNear(Building building, Vector3 point, float reach)
    {
        Vector3 edge = building.GetClosestEdgePoint(point);
        return new Vector2(edge.X - point.X, edge.Z - point.Z).Length() <= reach;
    }

    private Building? BuildingInSightAt(Vector2 screenPos) =>
        PlayerWorldPicking.TryRaycastWorld(_mainCamera, screenPos, out Node? hit, out _)
            && PlayerWorldPicking.FindAncestor<SideEntity>(hit) is Building building && IsInSight(building) ? building : null;

    private bool IsInSight(Building building) =>
        building.IsAlive && (MatchController.AreAllied(ActiveMatch, building.Side, LocalSide) || IsEnemyVisibleToPlayer(building));

    private bool IsFriendly(SideEntity entity, AbilityTargetLimits limits) =>
        limits.HasFlag(AbilityTargetLimits.OnlyOwnSide) ? entity.Side == LocalSide : MatchController.AreAllied(ActiveMatch, entity.Side, LocalSide);

    private bool IsEnemyInSight(SideEntity entity) =>
        !MatchController.AreAllied(ActiveMatch, entity.Side, LocalSide) && IsEnemyVisibleToPlayer(entity);

    private static EntityId IdOf(Node3D? target) => target switch
    {
        SideEntity entity => entity.Id,
        Deposit deposit => deposit.Id,
        _ => EntityId.None,
    };

    /// <summary>Gives the pointer the shape for what is under it; the HUD's controls keep their own.</summary>
    private void ShowAimCursor()
    {
        Input.CursorShape shape = Aim == null && AimedScheme == null && AimedRelic.IsNone && AimedAnswer == null ? Input.CursorShape.Arrow : CursorAt(GetViewport().GetMousePosition());
        if (shape != _shownCursor)
        {
            _shownCursor = shape;
            Input.SetDefaultCursorShape(shape);
        }
    }
}
