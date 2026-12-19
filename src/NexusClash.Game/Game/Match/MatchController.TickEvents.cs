using System.Collections.Generic;
using Godot;
using NexusClash.Entities;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Systems.Combat;

namespace NexusClash.Match;

/// <summary>
/// Plays the match's tick events on the views, filtered to what the local viewer saw
/// (<see cref="Observer"/>): shots become tracers and audio (<see cref="CombatEffects"/>; the LAN
/// Host sends every shot), hits show on their target's view, and a Combat robot that stopped
/// reports why. Defeats and the match's end play last (<see cref="PlayDefeats"/>, <see cref="PlayMatchEnded"/>).
/// </summary>
public sealed partial class MatchController
{
    /// <summary>Plays every event the match raised since the last call, once.</summary>
    internal void PlayTickEvents()
    {
        if (_simulation == null || _simulation.TickEvents.Count == 0)
        {
            return;
        }

        List<SideDefeated> defeats = new();
        bool ended = false;
        bool shotFired = false;
        // Only what the local viewer saw during the tick plays: a hidden shooter's shot keeps
        // its target end, and an entity that left sight plays no destruction.
        List<TickEvent> events = _simulation.TakeTickEvents();
        if (LanSync != null)
        {
            foreach (TickEvent tickEvent in events)
            {
                if (tickEvent is ShotFired raw)
                {
                    CombatEffects.SendToLan(this, raw);
                }
            }
        }

        foreach (TickEvent tickEvent in Observer.FilterEvents(events, _lastView, _simulation, LocalViewer))
        {
            switch (tickEvent)
            {
                case ShotFired shot:
                    CombatEffects.Play(this, shot);
                    shotFired = true;
                    break;
                case EntityDamaged damaged:
                    if (_netIds.TryGetEntity(damaged.Target.Value, out SideEntity? target) && target != null && GodotObject.IsInstanceValid(target))
                    {
                        target.ShowHit(damaged.HpAfter, damaged.Amount);
                    }

                    break;
                case CombatStopped stopped:
                    if (TryGetRobotView(stopped.Robot, out Robot robot) && robot.Combat != null)
                    {
                        NotifyCombatRobotStoppedWithNote(robot.Combat, CombatRobotLogic.FormatStop(stopped.Reason));
                    }

                    break;
                case SideDefeated defeated:
                    defeats.Add(defeated);
                    break;
                case NexusClash.Simulation.Matches.MatchEnded:
                    ended = true;
                    break;
            }
        }

        PlayDefeats(defeats);
        if (ended)
        {
            PlayMatchEnded();
        }

        // A shot outside a tick (an order, a test) can reveal a High-ground shooter: show it now.
        if (shotFired && !_inTick)
        {
            _fogOfWar?.Redraw();
        }
    }
}
