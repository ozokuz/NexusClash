using System.Collections.Generic;
using Godot;
using NexusClash.Match;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Hud.Weather;
using NexusClash.World.Environments;

namespace NexusClash.World.Islands;

/// <summary>A sign above every island that can fall, with what is left of its keel. Everybody sees them, through any fog.</summary>
public sealed partial class IslandSigns : Node3D
{
    [Export] private MatchController? _matchController;
    [Export] private PackedScene _signScene = null!;

    private readonly Dictionary<int, Label3D> _signs = [];

    public override void _EnterTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated += Draw;
        }
    }

    public override void _ExitTree()
    {
        if (_matchController != null)
        {
            _matchController.ViewUpdated -= Draw;
        }
    }

    /// <summary>What the sign of the island with <paramref name="mark"/> says; empty when there is none.</summary>
    public string TextOf(int mark) => _signs.TryGetValue(mark, out Label3D? sign) && sign.Visible ? sign.Text : string.Empty;

    private void Draw(MatchView view)
    {
        if (view.Ground is not { Islands.Count: > 0 } ground || _matchController!.Config.PlayedGround is not TimedGroundDefinition words)
        {
            return;
        }

        foreach (IslandView island in ground.Islands)
        {
            if (!_signs.TryGetValue(island.Mark, out Label3D? sign))
            {
                sign = _signScene.Instantiate<Label3D>();
                AddChild(sign);
                sign.Position += _matchController.OnGround(island.Center.ToGodot());
                _signs.Add(island.Mark, sign);
            }

            bool isGone = island.Falls && (ground.Closed & (1 << (island.Mark - 1))) != 0;
            sign.Visible = !isGone;
            string text = GroundText.Sign(island, words);
            if (sign.Text != text)
            {
                sign.Text = text;
            }
        }
    }
}
