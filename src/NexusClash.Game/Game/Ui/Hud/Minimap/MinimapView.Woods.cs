using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Entities.Deposits;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Fog;
using NexusClash.Simulation.Matches;
using NexusClash.World.Masses;

namespace NexusClash.Ui.Hud.Minimap;

/// <summary>
/// Woods and fields of rock, drawn into the terrain: every pixel that a piece of a fill covers takes on the colour of its Good or of its look as one mass, and so does one among Deposits
/// that stand close together, of a Good that its definition shows so. Any other Deposit is a dot. Only what is drawn of them on the Map counts, so nothing shows that the viewer hasn't found.
/// </summary>
public sealed partial class MinimapView
{
    /// <summary>How far apart two Deposits may stand to be of one wood, from edge to edge, in metres. Half of it is drawn round each.</summary>
    private const float WoodGap = 2.5f;

    /// <summary>How many others have to stand that near.</summary>
    private const int WoodNeighbours = 2;

    /// <summary>How much of the Good's colour covers the ground, in sight and out of it.</summary>
    private const float SeenWood = 0.8f;
    private const float RememberedWood = 0.45f;

    private readonly HashSet<EntityId> _woods = [];
    private Color[] _pixelWoods = [];
    private (DepositBatches? Batches, int Version) _drawnWoods;

    /// <summary>Whether <paramref name="deposit"/> shows as part of an area, not as a dot.</summary>
    public bool IsDepositInAreaOnMinimap(Deposit deposit)
    {
        System.ArgumentNullException.ThrowIfNull(deposit);
        return IsInArea(deposit.Id, deposit.GlobalPosition);
    }

    // Of a Deposit whose ground nobody has explored, as after a debug order, the area doesn't show.
    private bool IsInArea(EntityId id, Vector3 at) => _woods.Contains(id) && GetTerrainVisibilityAt(at) != VisibilityState.Unexplored;

    /// <summary>Notes which pixels woods cover now, and says whether they may have changed since the last look.</summary>
    private bool LookAtWoods()
    {
        DepositBatches? batches = _match?.DepositsContainer;
        (DepositBatches?, int) now = (batches, batches?.Version ?? 0);
        if (batches == null || now == _drawnWoods)
        {
            return false;
        }

        _drawnWoods = now;
        _woods.Clear();
        var pixels = new Color[_pixelWoods.Length];
        foreach (IGrouping<(DefinitionId Good, bool IsFill, bool IsMass), Deposit> kind in batches.Shown.GroupBy(deposit => (deposit.Good, IsFill: deposit.IsPartOfFill, IsMass: deposit.IsPartOfMass)))
        {
            Deposit[] all = [.. kind];
            if (!kind.Key.IsFill && !all[0].Definition.IsAreaOnMinimap)
            {
                continue;
            }

            Color colour = kind.Key.IsMass && batches.Mass is MassView mass ? mass.MapColour : GoodCatalog.GetMapColor(all[0].Good);
            foreach (Deposit deposit in all.Where(deposit => kind.Key.IsFill || all.Count(other => other != deposit && IsNear(deposit, other)) >= WoodNeighbours))
            {
                _woods.Add(deposit.Id);
                Paint(pixels, deposit, colour, kind.Key.IsFill ? 0f : WoodGap * 0.5f);
            }
        }

        for (int pixel = 0; pixel < pixels.Length; pixel++)
        {
            if (pixels[pixel] != _pixelWoods[pixel])
            {
                _lastPixelVisibility![pixel] = OutOfDate;
            }
        }

        _pixelWoods = pixels;
        return true;
    }

    private static bool IsNear(Deposit one, Deposit other)
    {
        Vector3 apart = (one.GlobalPosition - other.GlobalPosition).Abs();
        Vector2 reach = ((one.FootprintSize + other.FootprintSize) * 0.5f) + (Vector2.One * WoodGap);
        return apart.X <= reach.X && apart.Z <= reach.Y;
    }

    /// <summary>Gives <paramref name="colour"/> to every pixel within <paramref name="margin"/> metres of the footprint of <paramref name="deposit"/>, or at least the one it stands on.</summary>
    private void Paint(Color[] pixels, Deposit deposit, Color colour, float margin)
    {
        int side = _terrainCpuImage!.GetWidth();
        Vector2 middle = WorldToNormalizedMapPoint(deposit.GlobalPosition);
        Vector2 half = ((deposit.FootprintSize * 0.5f) + (Vector2.One * margin)) / _arenaSize;
        if (_terrainUpHeading is 90 or 270)
        {
            half = new Vector2(half.Y, half.X);
        }

        (int fromX, int toX) = Range(middle.X, half.X);
        (int fromY, int toY) = Range(1f - middle.Y, half.Y);
        for (int y = fromY; y <= toY; y++)
        {
            for (int x = fromX; x <= toX; x++)
            {
                pixels[(y * side) + x] = colour;
            }
        }

        // The pixels whose middle is covered.
        (int From, int To) Range(float at, float reach)
        {
            int own = Mathf.Clamp((int)(at * side), 0, side - 1);
            return (Mathf.Clamp(Mathf.CeilToInt(((at - reach) * side) - 0.5f), 0, own), Mathf.Clamp(Mathf.FloorToInt(((at + reach) * side) - 0.5f), own, side - 1));
        }
    }

    private Color WoodOver(Color ground, int pixel, VisibilityState visibility) => _pixelWoods[pixel] is { A: > 0f } wood
        ? visibility switch
        {
            VisibilityState.Visible => ground.Lerp(wood, SeenWood),
            VisibilityState.Explored => ground.Lerp(wood, RememberedWood),
            _ => ground,
        }
        : ground;
}
