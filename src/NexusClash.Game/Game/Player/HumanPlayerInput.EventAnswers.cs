using System;
using Godot;
using NexusClash.MapEvents.Contests;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.World;

namespace NexusClash.Player;

/// <summary>An answer at a Map event that waits for the player to click the place it is about.</summary>
public sealed record EventAnswer(EntityId Event, int Value, string Text);

/// <summary>What the local player says at a Map event in open country, and the Carts it sends there.</summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>The answer that waits for a place; null for none.</summary>
    public EventAnswer? AimedAnswer { get; private set; }

    /// <summary>Gives <paramref name="answer"/> at <paramref name="mapEvent"/>, or has the player click the place it is about first.</summary>
    public void AnswerAtEvent(EntityId mapEvent, FieldAnswerDefinition answer)
    {
        ArgumentNullException.ThrowIfNull(answer);
        if (!answer.NeedsPlace)
        {
            OrderForEvent(MatchOrder.ChooseAtEvent(LocalSide, mapEvent, answer.Value));
            return;
        }

        CancelAim();
        PutSchemeBack();
        StopClearing();
        AimedAnswer = new EventAnswer(mapEvent, answer.Value, answer.Text);
    }

    /// <summary><paramref name="count"/> Carts bring <paramref name="good"/> to <paramref name="mapEvent"/> from now on; 0 calls them off.</summary>
    public void SendCartsToEvent(EntityId mapEvent, DefinitionId good, int count) => OrderForEvent(MatchOrder.CartsToEvent(LocalSide, mapEvent, good, count));

    /// <summary>Takes a click or Esc while an answer waits for its place; true when it used it.</summary>
    private bool HandleAnswerInput(InputEvent @event)
    {
        if (AimedAnswer is not EventAnswer answer)
        {
            return false;
        }

        switch (@event)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click:
                if (PlayerWorldPicking.TryRaycastWorld(_mainCamera, click.Position, out _, out Vector3 point))
                {
                    AimedAnswer = null;
                    OrderForEvent(MatchOrder.ChooseAtEvent(LocalSide, answer.Event, answer.Value, point.ToNumerics()));
                }

                return true;
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right }:
            case InputEventKey { Pressed: true, Keycode: Key.Escape }:
                AimedAnswer = null;
                return true;
            default:
                return false;
        }
    }
}
