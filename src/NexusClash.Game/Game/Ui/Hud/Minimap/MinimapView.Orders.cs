using System;
using Godot;
using NexusClash.Player;
using NexusClash.Ui.Screens;

namespace NexusClash.Ui.Hud.Minimap;

/// <summary>Right-clicks on the Minimap as orders for the selection: a move, or an Attack-move with <see cref="GameActions.AttackMoveModifier"/> held; queued with <see cref="GameActions.AddModifier"/>.</summary>
public sealed partial class MinimapView
{
    /// <summary>Raised with the world point under a right-click, whether it is an Attack-move and whether it is queued.</summary>
    public event Action<Vector3, bool, bool>? OrderRequested;

    private void HandleOrderClick(InputEventMouseButton click)
    {
        if (MatchFlowController.IsOverlayActiveIn(this) || _terrainTexture == null)
        {
            return;
        }

        Vector2 size = Size;
        if (size.X <= 0f || size.Y <= 0f)
        {
            return;
        }

        float u = Mathf.Clamp(click.Position.X / size.X, 0f, 1f);
        float v = Mathf.Clamp(1f - click.Position.Y / size.Y, 0f, 1f);
        ControlBindings keys = ControlBindings.Current;
        OrderRequested?.Invoke(NormalizedMapPointToWorld(new Vector2(u, v)), keys.IsHeld(GameActions.AttackMoveModifier, click), keys.IsHeld(GameActions.AddModifier, click));
        AcceptEvent();
    }
}
