using System;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Events.Effects;
using NexusClash.Simulation.Events.Contests;
using NexusClash.Simulation.Events;

namespace NexusClash.Ui.Hud.MapEvents;

/// <summary>A hold from the first crate to the last: in the colours of who brought them, with a line wherever crates begin to pay more.</summary>
public sealed partial class HoldBar : Control
{
    [Export] private Color _empty = new(1f, 1f, 1f, 0.12f);
    [Export] private Color _step = new(1f, 0.76f, 0.25f);

    private HoldView? _hold;
    private PayPerCrate? _pay;

    public void Show(HoldView hold, PayPerCrate? pay)
    {
        if (hold != _hold || pay != _pay)
        {
            (_hold, _pay) = (hold, pay);
            QueueRedraw();
        }
    }

    public override void _EnterTree() => SidePaletteResource.Default.ColoursChanged += QueueRedraw;

    public override void _ExitTree() => SidePaletteResource.Default.ColoursChanged -= QueueRedraw;

    public override void _Draw()
    {
        if (_hold is not HoldView hold)
        {
            return;
        }

        float crate = Size.X / Math.Max(1, hold.Room);
        DrawRect(new Rect2(Vector2.Zero, Size), _empty);
        int at = 0;
        foreach (CratesOf crates in hold.Crates)
        {
            DrawRect(new Rect2(at * crate, 0f, crates.Count * crate, Size.Y), SidePaletteResource.Default.Of(crates.Side).Colour);
            at += crates.Count;
        }

        int end = 0;
        foreach (CrateStep step in _pay?.Steps ?? [])
        {
            end += step.Crates;
            if (end < hold.Room)
            {
                DrawLine(new Vector2(end * crate, -2f), new Vector2(end * crate, Size.Y + 2f), _step, 2f);
            }
        }
    }
}
