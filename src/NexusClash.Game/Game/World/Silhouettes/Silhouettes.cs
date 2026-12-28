using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Entities.Deposits;
using NexusClash.Entities.Units;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.World.Carts;

namespace NexusClash.World.Silhouettes;

/// <summary>
/// Has Units and Carts shine through the Deposits in front of them in their Side's colour, authored in silhouettes.tscn. It draws over their own models, so one that the player doesn't see
/// has none, and only those behind a Deposit get it, as each part costs another draw call.
/// </summary>
public sealed partial class Silhouettes : Node
{
    private static readonly StringName _colour = "colour";

    /// <summary>In how many frames everybody is looked at once.</summary>
    private const int Turns = 6;

    /// <summary>How high the middle of a Cart is, in metres.</summary>
    private const float CartMiddle = 0.6f;

    [Export] private MatchController? _matchController;
    [Export] private ShaderMaterial _look = null!;

    /// <summary>How much of what stands in front the colour covers.</summary>
    [Export] private float _opacity = 0.7f;

    private readonly Dictionary<SideId, ShaderMaterial> _looks = [];
    private readonly Dictionary<Node3D, MeshInstance3D[]> _shown = [];
    private int _turn;

    /// <summary>The Units and Carts that would shine through now where something hides them.</summary>
    public IReadOnlyCollection<Node3D> Shown => _shown.Keys;

    public override void _EnterTree() => SidePaletteResource.Default.ColoursChanged += Recolour;

    public override void _ExitTree() => SidePaletteResource.Default.ColoursChanged -= Recolour;

    public override void _Process(double delta)
    {
        if (_matchController is not { DepositsContainer: { } deposits } match || GetViewport().GetCamera3D() is not Camera3D camera)
        {
            return;
        }

        foreach (Node3D gone in _shown.Keys.Where(node => !IsInstanceValid(node)).ToArray())
        {
            _shown.Remove(gone);
        }

        _turn = (_turn + 1) % Turns;
        int number = 0;
        foreach (SideId side in match.Owners)
        {
            foreach (Unit unit in match.GetUnits(side))
            {
                if (++number % Turns == _turn && IsInstanceValid(unit))
                {
                    Show(unit, unit.IsAlive && unit.IsVisibleToPlayer && deposits.IsBehind(unit.DrawnMiddle, camera.GlobalPosition), side, unit.BodyParts);
                }
            }
        }

        foreach (CartVisual cart in CartViews.FindFor(match)?.Carts.Values ?? [])
        {
            if (++number % Turns == _turn && cart.View is { } view)
            {
                Show(cart, deposits.IsBehind(cart.GlobalPosition + (Vector3.Up * CartMiddle), camera.GlobalPosition), view.Side, [cart]);
            }
        }
    }

    private void Show(Node3D who, bool isBehind, SideId side, IEnumerable<Node3D> body)
    {
        if (isBehind == _shown.ContainsKey(who))
        {
            return;
        }

        if (!isBehind)
        {
            _shown.Remove(who, out MeshInstance3D[]? drawn);
            foreach (MeshInstance3D mesh in drawn!.Where(IsInstanceValid))
            {
                mesh.MaterialOverlay = null;
            }

            return;
        }

        MeshInstance3D[] meshes = [.. body.SelectMany(part => part.FindChildren("*", nameof(MeshInstance3D), owned: false).Prepend(part)).OfType<MeshInstance3D>()];
        foreach (MeshInstance3D mesh in meshes)
        {
            mesh.MaterialOverlay = LookOf(side);
        }

        _shown[who] = meshes;
    }

    private ShaderMaterial LookOf(SideId side)
    {
        if (!_looks.TryGetValue(side, out ShaderMaterial? look))
        {
            _looks[side] = look = (ShaderMaterial)_look.Duplicate();
            look.SetShaderParameter(_colour, ColourOf(side));
        }

        return look;
    }

    private void Recolour()
    {
        foreach ((SideId side, ShaderMaterial look) in _looks)
        {
            look.SetShaderParameter(_colour, ColourOf(side));
        }
    }

    private Color ColourOf(SideId side) => new(SidePaletteResource.Default.Of(side).Colour, _opacity);
}
