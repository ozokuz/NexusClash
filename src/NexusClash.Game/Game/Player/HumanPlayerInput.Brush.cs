using Godot;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Buildings;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Orders;
using NexusClash.Simulation.Views;
using NexusClash.World;
using NexusClash.World.Clearing;

namespace NexusClash.Player;

/// <summary>
/// The brush, the other way to say what to clear: it paints over trees and rocks while the button is held, and letting go gives the Order, as with an area. The player's choice of it and
/// its size stay for the whole match.
/// </summary>
public sealed partial class HumanPlayerInput
{
    /// <summary>The sizes of the brush in metres from its middle, smallest first.</summary>
    [Export] private float[] _brushSizes = [1.5f, 3f, 4.5f, 6f, 9f];
    [Export] private int _brushSize = 1;

    private BrushPath? _brushPath;
    private MatchView? _brushedIn;

    /// <summary>True when what is to be cleared is painted, and not one piece or an area.</summary>
    public bool IsBrushing { get; private set; }

    /// <summary>How far the brush reaches from its middle, in metres.</summary>
    public float BrushRadius => _brushSizes[_brushSize];

    /// <summary>Takes the brush for the area or the area for the brush while something is to be cleared.</summary>
    private bool SwitchBrush()
    {
        if (!IsClearing)
        {
            return false;
        }

        IsBrushing = !IsBrushing;
        LetGoOfArea();
        return true;
    }

    /// <summary>Makes the brush <paramref name="steps"/> sizes larger, also for the stroke that is being painted.</summary>
    private bool ResizeBrush(int steps)
    {
        if (!IsClearing || !IsBrushing)
        {
            return false;
        }

        _brushSize = Mathf.Clamp(_brushSize + steps, 0, _brushSizes.Length - 1);
        return true;
    }

    /// <summary>Goes on with the stroke to <paramref name="screenPos"/>. While the button is up, it shows what a single dab there would take.</summary>
    private void PaintTo(MatchController match, MatchView view, MatchDefinitions definitions, Vector2 screenPos)
    {
        if (PlayerWorldPicking.TryIntersectGround(_mainCamera, screenPos, match.Map?.Terrain, out Vector3 ground))
        {
            System.Numerics.Vector3 place = OnMap(match, ground).ToNumerics();
            _brushPath = _clearFrom is (_, Vector3 from) ? _brushPath ?? new BrushPath(from.ToNumerics()) : new BrushPath(place);
            _brushPath.MoveTo(place);
        }

        if (_brushPath == null)
        {
            ClearDraft = null;
            return;
        }

        var area = ClearArea.Of(_brushPath.With(BrushRadius));
        if (ClearDraft?.Area != area || !ReferenceEquals(view, _brushedIn))
        {
            _brushedIn = view;
            ClearDraft = new ClearDraft(EntityId.None, area, ClearingPreview.ForArea(view, definitions, match.StartSettings(), area));
        }
    }

    private string BrushHint(MatchController match, int workers) =>
        ClearDraft is not ClearDraft draft || (_clearFrom == null && draft.Preview.Pieces.Count == 0) ? ClearingText.HowToPaint
            : ClearingText.OfArea(draft.Preview, match.Config, workers) + (_brushPath?.IsFull == true ? $"\n{ClearingText.StrokeIsFull}" : string.Empty);
}
