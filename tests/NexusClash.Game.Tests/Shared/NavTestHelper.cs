using System.Threading.Tasks;
using GdUnit4;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.MapGeneration;
using NexusClash.World;

namespace NexusClash.Tests.Shared;

internal static class NavTestHelper
{
    public static async Task<ArenaBuildResult> BuildArenaAndSyncAsync(
        ISceneRunner runner,
        Node3D parent,
        MatchConfig? config = null,
        GeneratedMap? map = null)
    {
        Rid mapRid = parent.GetWorld3D().NavigationMap;
        uint iterBefore = NavigationServer3D.MapGetIterationId(mapRid);
        ArenaBuildResult arena = ArenaBuilder.BuildArena(parent, config, map: map);
        Rid arenaMapRid = arena.NavigationRegion.GetNavigationMap();

        for (int i = 0; i < 60; i++)
        {
            await runner.SimulateFrames(1);
            if (NavigationServer3D.MapGetIterationId(arenaMapRid) > iterBefore)
            {
                Vector3[] probe = NavigationServer3D.MapGetPath(
                    arenaMapRid,
                    new Vector3(-28f, 0f, -28f),
                    new Vector3(28f, 0f, 28f),
                    optimize: false);
                if (probe != null && probe.Length > 0)
                {
                    return arena;
                }
            }
        }

        return arena;
    }

    public static async Task WaitForNavMapSync(ISceneRunner runner, Rid mapRid, uint previousIteration, int maxFrames = 60)
    {
        for (int i = 0; i < maxFrames; i++)
        {
            await runner.SimulateFrames(1);
            if (NavigationServer3D.MapGetIterationId(mapRid) > previousIteration)
            {
                return;
            }
        }
    }

    public static void DisposeArenaRoot(Node3D root)
    {
        if (root == null || !GodotObject.IsInstanceValid(root))
        {
            return;
        }

        root.GetParent()?.RemoveChild(root);
        root.Free();
    }
}
