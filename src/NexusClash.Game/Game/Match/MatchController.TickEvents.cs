using Godot;
using NexusClash.Entities;
using NexusClash.Entities.Robots;
using NexusClash.Entities.Robots.CombatRobot;
using NexusClash.Simulation.Matches;
using NexusClash.Systems.Combat;

namespace NexusClash.Match;

/// <summary>
/// Plays the match's tick events on the views: shots become tracers, audio and LAN shot packets
/// (<see cref="CombatEffects"/>), hits show on their target's view, and a Combat robot that stopped
/// reports why.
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

        bool shotFired = false;
        foreach (TickEvent tickEvent in _simulation.TakeTickEvents())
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
            }
        }

        // A shot outside a tick (an order, a test) can reveal a High-ground shooter: show it now.
        if (shotFired && !_inTick)
        {
            _fogOfWar?.Redraw();
        }
    }
}
