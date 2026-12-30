using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Data;
using NexusClash.Match;
using NexusClash.Player;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Goods;
using NexusClash.Simulation.Matches;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;
using NexusClash.World;
using NexusClash.World.Carts;

namespace NexusClash.Ui.Hud.Flow;

/// <summary>
/// What flows, while <see cref="GameActions.ShowFlow"/> is held, authored in flow_view.tscn: the world turns grey, every line stands
/// between its two ends with what it brought there and back in its last cycle, Goods on the way are dots in their colours, and crossings go
/// from grey to red by how long Carts wait there. Hoists, balloons and pipes stand between their ends in the same way. It lies behind the panels of the HUD.
/// </summary>
public sealed partial class FlowView : Control
{
    private const float IconSize = 18f;
    private const float RowHeight = 22f;

    /// <summary>How many steps of a line are looked at to find the part of it that is on the screen.</summary>
    private const int Steps = 24;

    [Export] private float _calmSeconds;
    [Export] private float _jamSeconds;
    private static Color _calm => UiTheme.TextMuted;
    private static Color _slow => UiTheme.Attention;
    private static Color _jam => UiTheme.Palette("world_bar_low");
    private static Color _lineColor => UiTheme.Palette("flow_line");
    private static Color _plate => new(UiTheme.Palette("field"), 0.88f);
    private static Color _outline => new(UiTheme.Palette("outline"), 0.85f);
    private static Color _short => UiTheme.Attention;
    private static Color _empty => UiTheme.TextMuted;
    [Export] private Font _font = null!;
    [Export] private int _fontSize;

    private readonly List<Rect2> _plates = [];
    private MatchController? _match;

    /// <summary>Knows whether the key counts now.</summary>
    public HumanPlayerInput? PlayerInput { get; set; }

    /// <summary>Shows it without the key: for screenshots and tests.</summary>
    public bool IsKept { get; set; }

    /// <summary>What it draws now, one text for each line: "12 Wood, 3 Stone back".</summary>
    public IReadOnlyList<string> LineTexts { get; private set; } = [];

    public void Bind(MatchController? match)
    {
        _match = match;
        Visible = false;
    }

    public override void _Process(double delta)
    {
        bool isWanted = _match != null && IsInstanceValid(_match) && _match.LastView?.Carts != null
            && (IsKept || (ControlBindings.Current.IsHeld(GameActions.ShowFlow) && PlayerInput?.IsLive(GameActions.ShowFlow) == true && GetViewport().GuiGetFocusOwner() is not (LineEdit or TextEdit)));
        UiKit.SetActive(this, isWanted);
        if (isWanted)
        {
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        if (_match is not { LastView: { Carts: CartsView carts } view } match || GetViewport().GetCamera3D() is not Camera3D camera)
        {
            return;
        }

        MatchGoods goods = match.Config.Goods;
        _plates.Clear();
        LineView[] lines = [.. carts.Lines];
        (LineView line, Vector2 at, Vector2 way)[] middles = [.. lines.Select(line => (line, middle: DrawConnection(line, view, camera)))
            .Where(each => each.middle != null).Select(each => (each.line, each.middle!.Value.At, each.middle.Value.Way))];
        LinkView[] links = [.. view.Links.Where(link => link.Detail != null)];
        (LinkView link, Vector2 at, Vector2 way)[] overs = [.. links.Select(link => (link, middle: DrawWay(link.From.ToGodot(), link.To.ToGodot(), camera)))
            .Where(each => each.middle != null).Select(each => (each.link, each.middle!.Value.At, each.middle.Value.Way))];
        DrawGoods(match, view, carts, camera);
        foreach (CrossingView crossing in carts.Crossings)
        {
            DrawCrossing(crossing, CartViews.CenterOf(match, crossing.Cell), camera);
        }

        // Last, so that no dot hides a number.
        float cycle = match.Config.Carts?.CycleSeconds ?? 0f;
        foreach ((LineView line, Vector2 at, Vector2 way) in middles)
        {
            DrawAmounts(line, at, way, goods, view.Tick, cycle);
        }

        foreach ((LinkView link, Vector2 at, Vector2 way) in overs)
        {
            DrawLink(link, at, way, goods);
        }

        LineTexts = [.. lines.Select(line => TextOf(line, goods, view.Tick, cycle)), .. links.Select(link => TextOf(link, goods))];
    }

    private static string TextOf(LinkView link, MatchGoods goods) =>
        $"{NameOf(link.Kind)}: {link.Detail!.ToB} {(link.Detail.Good is DefinitionId good ? goods.GetDisplayName(good) : "Goods")} over, {link.Detail.ToA} back";

    private static string NameOf(LinkKind kind) => kind switch { LinkKind.Hoist => "Hoist", LinkKind.Balloon => "Balloon", _ => "Pipe" };

    private static string TextOf(LineView line, MatchGoods goods, long tick, float cycle) =>
        $"{FlowText.There(line, tick, cycle)} {goods.GetDisplayName(line.Good)}" + (line.ReturnGood is DefinitionId back ? $", {FlowText.Back(line, tick, cycle)} {goods.GetDisplayName(back)} back" : string.Empty);

    /// <summary>The colour of a crossing where Carts wait for <paramref name="seconds"/>.</summary>
    public Color ColorOf(float seconds)
    {
        float middle = (_calmSeconds + _jamSeconds) * 0.5f;
        return seconds <= middle
            ? _calm.Lerp(_slow, Mathf.Clamp((seconds - _calmSeconds) / (middle - _calmSeconds), 0f, 1f))
            : _slow.Lerp(_jam, Mathf.Clamp((seconds - middle) / (_jamSeconds - middle), 0f, 1f));
    }

    /// <summary>Draws a line from end to end and answers the middle of what is on the screen, with the way it goes; null when none of it is.</summary>
    private (Vector2 At, Vector2 Way)? DrawConnection(LineView line, MatchView view, Camera3D camera)
    {
        if (!view.TryGetBuilding(line.From, out BuildingView from) || !view.TryGetBuilding(line.To, out BuildingView to))
        {
            return null;
        }

        return DrawWay(from.Position.ToGodot(), to.Position.ToGodot(), camera);
    }

    private (Vector2 At, Vector2 Way)? DrawWay(Vector3 from, Vector3 to, Camera3D camera)
    {
        Vector2? first = null;
        Vector2 last = default;
        Rect2 screen = GetRect().Grow(-40f);
        for (int i = 0; i <= Steps; i++)
        {
            Vector3 at = from.Lerp(to, i / (float)Steps);
            if (camera.IsPositionBehind(at) || camera.UnprojectPosition(at) is var point && !screen.HasPoint(point))
            {
                continue;
            }

            first ??= point;
            last = point;
        }

        if (first is not Vector2 start || start.IsEqualApprox(last))
        {
            return null;
        }

        DrawLine(start, last, _outline, 3.5f, antialiased: true);
        DrawLine(start, last, _lineColor, 1.5f, antialiased: true);
        return (start.Lerp(last, 0.5f), (last - start).Normalized());
    }

    private void DrawGoods(MatchController match, MatchView view, CartsView carts, Camera3D camera)
    {
        foreach (UnitView unit in view.Units)
        {
            if (unit.Load is GoodAmount load && (match.IsSpectating || match.AreAllies(unit.Side, match.LocalSide)))
            {
                DrawLoad(unit.Position.ToGodot() + (Vector3.Up * 0.8f), 3f, match.Config.Goods.Find(load.Good)?.BarColor ?? Colors.White, camera);
            }
        }

        foreach (LinkView link in view.Links)
        {
            if (link is { Detail: not null, Load: { } over })
            {
                Vector3 at = link.InAir?.ToGodot() ?? link.From.ToGodot().Lerp(link.To.ToGodot(), link.Share);
                DrawLoad(at + (Vector3.Up * 0.4f), 6.5f, match.Config.Goods.Find(over.Good)?.BarColor ?? Colors.White, camera);
            }
        }

        var drawn = CartViews.FindFor(match);
        foreach (CartView cart in carts.Carts)
        {
            if (cart.Detail == null)
            {
                continue;
            }

            Vector3 at = (drawn?.Carts.GetValueOrDefault(cart.Id)?.GlobalPosition ?? cart.Position.ToGodot()) + (Vector3.Up * 0.4f);
            DrawLoad(at, cart.Load == null ? 4f : 6.5f, cart.Load is { } held ? match.Config.Goods.Find(held.Good)?.BarColor ?? Colors.White : _empty, camera);
        }
    }

    private void DrawLoad(Vector3 at, float radius, Color color, Camera3D camera)
    {
        if (!camera.IsPositionBehind(at))
        {
            Vector2 point = camera.UnprojectPosition(at);
            UiDot.Draw(this, point, radius + 1.5f, _outline);
            UiDot.Draw(this, point, radius, color);
        }
    }

    private void DrawCrossing(CrossingView crossing, Vector3 ground, Camera3D camera)
    {
        if (camera.IsPositionBehind(ground))
        {
            return;
        }

        Vector2 at = camera.UnprojectPosition(ground);
        Color color = ColorOf(crossing.Seconds);
        bool isCalm = crossing.Seconds < _calmSeconds;
        float radius = isCalm ? 6f : 13f;
        UiDot.Draw(this, at, radius + 2f, _outline);
        UiDot.Draw(this, at, radius, color);
        if (!isCalm)
        {
            string text = $"{Mathf.RoundToInt(crossing.Seconds)}s";
            Vector2 size = _font.GetStringSize(text, fontSize: _fontSize - 1);
            DrawString(_font, at + new Vector2(-size.X * 0.5f, size.Y * 0.3f), text, fontSize: _fontSize - 1, modulate: _outline with { A = 1f });
        }
    }

    /// <summary>The plate of a line: what goes there with an arrow that way, what comes back with one the other way, and its Carts when it lacks some.</summary>
    private void DrawAmounts(LineView line, Vector2 at, Vector2 way, MatchGoods goods, long tick, float cycle)
    {
        List<(Texture2D? Icon, string Text, Vector2 Way, Color Color)> parts = [(goods.GetIcon(line.Good), $"{FlowText.There(line, tick, cycle)}", way, Colors.White)];
        if (line.ReturnGood is DefinitionId back)
        {
            parts.Add((goods.GetIcon(back), $"{FlowText.Back(line, tick, cycle)}", -way, Colors.White));
        }

        if (line.Carts < line.Wanted)
        {
            parts.Add((null, $"{line.Carts}/{line.Wanted} Carts", Vector2.Zero, _short));
        }

        DrawPlate(parts, at);
    }

    /// <summary>The plate of a hoist, a balloon or a pipe: what came to each end, and in red that nothing goes now.</summary>
    private void DrawLink(LinkView link, Vector2 at, Vector2 way, MatchGoods goods)
    {
        Texture2D? icon = link.Detail!.Good is DefinitionId good ? goods.GetIcon(good) : null;
        List<(Texture2D? Icon, string Text, Vector2 Way, Color Color)> parts = [(null, NameOf(link.Kind), Vector2.Zero, link.Trouble == null ? UiTheme.TextLight : _short)];
        if (link.Detail.ToB > 0 || link.Detail.ToA == 0)
        {
            parts.Add((icon, $"{link.Detail.ToB}", way, Colors.White));
        }

        if (link.Detail.ToA > 0)
        {
            parts.Add((icon, $"{link.Detail.ToA}", -way, Colors.White));
        }

        DrawPlate(parts, at);
    }

    private void DrawPlate(List<(Texture2D? Icon, string Text, Vector2 Way, Color Color)> parts, Vector2 at)
    {
        float width = 6f + parts.Sum(WidthOf);
        Rect2 plate = new(at - new Vector2(width * 0.5f, RowHeight * 0.5f), new Vector2(width, RowHeight));
        while (_plates.Exists(other => other.Intersects(plate)))
        {
            plate.Position += new Vector2(0f, RowHeight + 2f);
        }

        _plates.Add(plate);
        DrawRect(plate, _plate);
        float x = plate.Position.X + 6f;
        float middle = plate.GetCenter().Y;
        foreach ((Texture2D? icon, string text, Vector2 goes, Color color) in parts)
        {
            float left = x;
            if (goes != Vector2.Zero)
            {
                Vector2 tip = new(x + 6f, middle);
                Vector2 aside = goes.Orthogonal() * 5f;
                DrawColoredPolygon([tip + (goes * 6f), tip - (goes * 5f) + aside, tip - (goes * 5f) - aside], _lineColor);
                x += 15f;
            }

            if (icon != null)
            {
                DrawTextureRect(icon, new Rect2(x, middle - (IconSize * 0.5f), IconSize, IconSize), false);
                x += IconSize + 3f;
            }

            DrawString(_font, new Vector2(x, middle + (_fontSize * 0.36f)), text, fontSize: _fontSize, modulate: color);
            x = left + WidthOf((icon, text, goes, color));
        }
    }

    private float WidthOf((Texture2D? Icon, string Text, Vector2 Way, Color Color) part) =>
        (part.Way == Vector2.Zero ? 0f : 15f) + (part.Icon == null ? 0f : IconSize + 3f) + _font.GetStringSize(part.Text, fontSize: _fontSize).X + 8f;
}
