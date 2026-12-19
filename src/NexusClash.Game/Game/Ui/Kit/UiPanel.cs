using System.Collections.Generic;
using Godot;

namespace NexusClash.Ui.Kit;

/// <summary>
/// A rounded UiKit panel authored in ui_panel.tscn (column), ui_panel_row.tscn (row) or
/// ui_panel_free.tscn (no layout). Its look comes from a PanelContainer theme variation; the
/// script only sizes the panel to its content.
/// </summary>
public sealed partial class UiPanel : PanelContainer
{
    [Export] private Control _content = null!;
    [Export] private MarginContainer? _contentMargin;
    [Export] private Control? _topStrip;
    [Export] private float _fixedWidth;
    [Export] private float _maxWidth;
    [Export] private float _minWidth;
    [Export] private float _minHeight;

    private readonly Dictionary<Label, TextServer.AutowrapMode> _originalWrapModes = new();

    public StyleBoxFlat? Style => GetThemeStylebox("panel") as StyleBoxFlat;
    public Control Content => _content;
    public Control? TopStrip => _topStrip;
    public MarginContainer? Margin => _contentMargin;
    public Color BackgroundColor => Style != null ? Style.BgColor : Colors.Transparent;
    public Color BorderColor => Style != null ? Style.BorderColor : Colors.Transparent;
    public bool HasShadow => Style != null && Style.ShadowSize > 0;
    public int CornerRadius => Style != null ? Style.CornerRadiusTopLeft : 0;
    public float MaxWidth => _maxWidth;

    /// <summary>Sets the content-sizing limits (see <see cref="UiPanelOptions"/>).</summary>
    public void ConfigureSizing(float width, float maxW, float minW, float minH)
    {
        _fixedWidth = width;
        _maxWidth = maxW;
        _minWidth = minW;
        _minHeight = minH;
    }

    internal void SetTopStrip(Control strip, float height)
    {
        _topStrip = strip;
        if (_contentMargin != null)
        {
            int top = _contentMargin.GetThemeConstant("margin_top");
            _contentMargin.AddThemeConstantOverride("margin_top", top + Mathf.RoundToInt(height));
        }
    }

    /// <summary>Recalculates size to fit content, enforcing MaxWidth / FixedWidth / MinWidth.</summary>
    public void RefitToContent()
    {
        if (_fixedWidth > 0f)
        {
            CustomMinimumSize = new Vector2(_fixedWidth, _minHeight);
            Vector2 minSz = GetCombinedMinimumSize();
            Size = new Vector2(_fixedWidth, Mathf.Max(_minHeight, minSz.Y));
            return;
        }

        if (_maxWidth > 0f)
        {
            List<Label> wrappableLabels = new();
            CollectWrappableLabels(_content, wrappableLabels);

            // Measure natural unwrapped size by disabling wrapping on all wrappable labels.
            // In Godot, wrapping Labels report 0 minimum width (and huge height before layout),
            // which otherwise collapses auto-sized panels to 1-character vertical strips.
            for (int i = 0; i < wrappableLabels.Count; i++)
            {
                Label lbl = wrappableLabels[i];
                lbl.AutowrapMode = TextServer.AutowrapMode.Off;
                lbl.CustomMinimumSize = Vector2.Zero;
            }

            CustomMinimumSize = Vector2.Zero;
            Vector2 natural = MeasurePanelNaturalSize();
            float targetW = Mathf.Clamp(Mathf.Ceil(natural.X), _minWidth, _maxWidth);

            // Compute horizontal padding so we can calculate exact synchronous wrapped heights.
            float padH = 0f;
            if (_contentMargin != null)
            {
                padH += _contentMargin.GetThemeConstant("margin_left")
                    + _contentMargin.GetThemeConstant("margin_right");
            }
            StyleBox panelStyle = GetThemeStylebox("panel");
            if (panelStyle != null)
            {
                padH += panelStyle.GetMinimumSize().X;
            }

            float innerW = Mathf.Max(1f, targetW - padH);
            float extraWrapH = 0f;

            for (int i = 0; i < wrappableLabels.Count; i++)
            {
                Label lbl = wrappableLabels[i];
                Vector2 unwrappedSize = MeasureLabelSize(lbl, -1f);
                float availW = ComputeAvailableWidthForLabel(lbl, innerW);

                if (unwrappedSize.X <= availW + 1f)
                {
                    // Fits on a single line: keep wrapping off so Godot never collapses it.
                    lbl.AutowrapMode = TextServer.AutowrapMode.Off;
                    lbl.CustomMinimumSize = Vector2.Zero;
                    continue;
                }

                // Needs wrapping: calculate exact wrapped height at availW synchronously.
                lbl.AutowrapMode = _originalWrapModes[lbl];
                Vector2 wrappedTextSize = MeasureLabelSize(lbl, availW);
                float textH = Mathf.Max(unwrappedSize.Y, Mathf.Ceil(wrappedTextSize.Y));

                extraWrapH += Mathf.Max(0f, textH - unwrappedSize.Y);
                lbl.CustomMinimumSize = new Vector2(availW, textH);
                lbl.Size = new Vector2(availW, textH);
            }

            float targetH = Mathf.Max(_minHeight, Mathf.Ceil(natural.Y + extraWrapH));
            Vector2 targetSize = new(targetW, targetH);
            CustomMinimumSize = targetSize;
            Size = targetSize;
            // Godot's Control.Size setter clamps against the cached container min-size until
            // deferred UpdateMinimumSize() flushes at end-of-frame; schedule a deferred apply
            // so panels shrink cleanly when a label transitions from wrapping to single-line.
            SetDeferred(Control.PropertyName.Size, targetSize);
        }
        else
        {
            Vector2 minSz = GetCombinedMinimumSize();
            Size = new Vector2(Mathf.Max(_minWidth, minSz.X), Mathf.Max(_minHeight, minSz.Y));
        }
    }

    private void CollectWrappableLabels(Node node, List<Label> results)
    {
        int count = node.GetChildCount();
        for (int i = 0; i < count; i++)
        {
            Node child = node.GetChild(i);
            if (child is Control ctrl && !ctrl.Visible)
            {
                continue;
            }

            if (child is Label lbl)
            {
                if (!_originalWrapModes.TryGetValue(lbl, out TextServer.AutowrapMode orig))
                {
                    if (lbl.AutowrapMode != TextServer.AutowrapMode.Off)
                    {
                        orig = lbl.AutowrapMode;
                        _originalWrapModes[lbl] = orig;
                        results.Add(lbl);
                    }
                }
                else if (orig != TextServer.AutowrapMode.Off)
                {
                    results.Add(lbl);
                }
            }
            else if (child.GetChildCount() > 0)
            {
                CollectWrappableLabels(child, results);
            }
        }
    }

    private static float ComputeAvailableWidthForLabel(Label lbl, float containerInnerW)
    {
        float avail = containerInnerW;
        if (lbl.GetParent() is HBoxContainer hbox)
        {
            int sep = hbox.GetThemeConstant("separation");
            int visibleSiblings = 0;
            float siblingWidth = 0f;
            int count = hbox.GetChildCount();
            for (int i = 0; i < count; i++)
            {
                if (hbox.GetChild(i) is Control sib && sib != lbl && sib.Visible)
                {
                    visibleSiblings++;
                    siblingWidth += sib.GetCombinedMinimumSize().X;
                }
            }

            avail -= siblingWidth + visibleSiblings * sep;
        }

        return Mathf.Max(1f, avail);
    }

    private Vector2 MeasurePanelNaturalSize()
    {
        StyleBox panelStyle = GetThemeStylebox("panel");
        Vector2 styleMin = panelStyle != null ? panelStyle.GetMinimumSize() : Vector2.Zero;
        Control root = (Control?)_contentMargin ?? _content;
        if (root == null)
        {
            return styleMin;
        }

        return MeasureControlNaturalSize(root) + styleMin;
    }

    private static Vector2 MeasureControlNaturalSize(Control ctrl)
    {
        if (ctrl == null || !ctrl.Visible)
        {
            return Vector2.Zero;
        }

        if (ctrl is Label lbl)
        {
            Vector2 sz = MeasureLabelSize(lbl, -1f);
            return new Vector2(Mathf.Max(sz.X, lbl.CustomMinimumSize.X), Mathf.Max(sz.Y, lbl.CustomMinimumSize.Y));
        }

        if (ctrl is MarginContainer margin)
        {
            Vector2 inner = Vector2.Zero;
            int count = margin.GetChildCount();
            for (int i = 0; i < count; i++)
            {
                if (margin.GetChild(i) is Control child && child.Visible)
                {
                    Vector2 c = MeasureControlNaturalSize(child);
                    inner.X = Mathf.Max(inner.X, c.X);
                    inner.Y = Mathf.Max(inner.Y, c.Y);
                }
            }

            float ml = margin.GetThemeConstant("margin_left");
            float mr = margin.GetThemeConstant("margin_right");
            float mt = margin.GetThemeConstant("margin_top");
            float mb = margin.GetThemeConstant("margin_bottom");
            return new Vector2(
                Mathf.Max(inner.X + ml + mr, margin.CustomMinimumSize.X),
                Mathf.Max(inner.Y + mt + mb, margin.CustomMinimumSize.Y));
        }

        if (ctrl is VBoxContainer vbox)
        {
            int sep = vbox.GetThemeConstant("separation");
            float maxW = 0f;
            float totalH = 0f;
            int vis = 0;
            int count = vbox.GetChildCount();
            for (int i = 0; i < count; i++)
            {
                if (vbox.GetChild(i) is Control child && child.Visible)
                {
                    Vector2 c = MeasureControlNaturalSize(child);
                    maxW = Mathf.Max(maxW, c.X);
                    totalH += c.Y;
                    vis++;
                }
            }
            if (vis > 1)
            {
                totalH += (vis - 1) * sep;
            }

            return new Vector2(
                Mathf.Max(maxW, vbox.CustomMinimumSize.X),
                Mathf.Max(totalH, vbox.CustomMinimumSize.Y));
        }

        if (ctrl is HBoxContainer hbox)
        {
            int sep = hbox.GetThemeConstant("separation");
            float totalW = 0f;
            float maxH = 0f;
            int vis = 0;
            int count = hbox.GetChildCount();
            for (int i = 0; i < count; i++)
            {
                if (hbox.GetChild(i) is Control child && child.Visible)
                {
                    Vector2 c = MeasureControlNaturalSize(child);
                    totalW += c.X;
                    maxH = Mathf.Max(maxH, c.Y);
                    vis++;
                }
            }
            if (vis > 1)
            {
                totalW += (vis - 1) * sep;
            }

            return new Vector2(
                Mathf.Max(totalW, hbox.CustomMinimumSize.X),
                Mathf.Max(maxH, hbox.CustomMinimumSize.Y));
        }

        return ctrl.GetCombinedMinimumSize();
    }

    private static Vector2 MeasureLabelSize(Label lbl, float maxLineWidth)
    {
        Font font = lbl.GetThemeFont("font");
        int fontSize = lbl.GetThemeFontSize("font_size");
        if (font == null || fontSize <= 0)
        {
            return lbl.GetCombinedMinimumSize();
        }

        if (string.IsNullOrEmpty(lbl.Text))
        {
            return new Vector2(0f, Mathf.Ceil(font.GetHeight(fontSize)));
        }

        if (maxLineWidth <= 0f && !lbl.Text.Contains('\n'))
        {
            Vector2 single = font.GetStringSize(lbl.Text, HorizontalAlignment.Left, -1f, fontSize);
            return new Vector2(Mathf.Ceil(single.X), Mathf.Ceil(Mathf.Max(single.Y, font.GetHeight(fontSize))));
        }

        TextServer.LineBreakFlag flags = maxLineWidth > 0f
            ? TextServer.LineBreakFlag.Mandatory | TextServer.LineBreakFlag.WordBound
            : TextServer.LineBreakFlag.Mandatory;
        Vector2 sz = font.GetMultilineStringSize(lbl.Text, HorizontalAlignment.Left, maxLineWidth, fontSize, -1, flags);
        return new Vector2(Mathf.Ceil(sz.X), Mathf.Ceil(sz.Y));
    }
}
