using Godot;
using NexusClash.Glades;
using NexusClash.Glades.Relics;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.World;

namespace NexusClash.Player;

/// <summary>A Relic of the local player that works on a place or on a Good: one picked on the card of its Glade waits for a left-click there, until a right-click or Esc puts it back.</summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>The Relic waiting for its target; none when none is.</summary>
    public EntityId AimedRelic { get; private set; }

    /// <summary>Picks <paramref name="relic"/> to be used on the next target clicked; picking it again puts it back.</summary>
    public void AimRelic(EntityId relic)
    {
        bool wasAimed = AimedRelic == relic;
        CancelAim();
        PutSchemeBack();
        if (RefusalToGiveOrders() is string refusal)
        {
            ActiveMatch?.ReportRefusal(refusal);
        }
        else if (!wasAimed)
        {
            ReadyForAim();
            AimedRelic = relic;
            AimedSchemeChanged?.Invoke();
        }
    }

    /// <summary>What a left-click does with the picked Relic; empty when none is.</summary>
    public string RelicHint() => RelicInHand() is not BurdenDefinition relic ? string.Empty
        : IsForGood(relic) ? $"{relic.DisplayName}: pick a Good in the Market" : $"Left-click to use the {relic.DisplayName} here";

    /// <summary>Uses the picked Relic on <paramref name="good"/> of the Market; false when none waits for a Good, so the click means something else.</summary>
    public bool ConfirmRelicOnGood(DefinitionId good)
    {
        if (RelicInHand() is not BurdenDefinition relic || !IsForGood(relic))
        {
            return false;
        }

        GiveGladeOrder(MatchOrder.UseRelic(LocalSide, AimedRelic, good: good));
        AimedRelic = EntityId.None;
        return true;
    }

    private static bool IsForGood(BurdenDefinition relic) => System.Array.Exists(relic.Relic!.Powers, power => power is PlayOnGoodDefinition);

    private BurdenDefinition? RelicInHand()
    {
        if (!AimedRelic.IsNone && ActiveMatch is { HasMatchEnded: false, LastView.Glades: GladesView glades } match)
        {
            foreach (GladeBurdenView burden in glades.Burdens)
            {
                if (burden.Id == AimedRelic && burden.IsAtWork && burden.Side == match.ControlledSeat)
                {
                    return match.Config.FindBurden(burden.Kind);
                }
            }
        }

        AimedRelic = EntityId.None;
        return null;
    }

    /// <summary>Takes a click or Esc while a Relic waits for its target; true when it used it.</summary>
    private bool HandleRelicInput(InputEvent @event)
    {
        if (RelicInHand() is not BurdenDefinition relic)
        {
            return false;
        }

        switch (@event)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click:
                if (!IsForGood(relic) && PlayerWorldPicking.TryRaycastWorld(_mainCamera, click.Position, out _, out Vector3 point))
                {
                    GiveGladeOrder(MatchOrder.UseRelic(LocalSide, AimedRelic, point.ToNumerics()));
                    AimedRelic = EntityId.None;
                }

                return true;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }:
            case InputEventKey { Pressed: true, Keycode: Key.Escape }:
                AimedRelic = EntityId.None;
                return true;
            default:
                return false;
        }
    }
}
