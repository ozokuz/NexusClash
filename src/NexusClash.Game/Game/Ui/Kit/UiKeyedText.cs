using Godot;
using NexusClash.Player;

namespace NexusClash.Ui.Kit;

/// <summary>
/// A text that may name keys as <see cref="KeyText"/> says, authored in its scene or given in code: it shows them as key caps, in the colours of a
/// <see cref="UiHotkeyBadge"/>, and follows when the player changes one. It is as high as its text.
/// </summary>
public sealed partial class UiKeyedText : RichTextLabel
{
    private ControlBindings? _bindings;
    private string? _source;

    /// <summary>The text with its places for keys.</summary>
    public string Source
    {
        get => _source ?? Text;
        set
        {
            if (_source != value)
            {
                _source = value;
                ShowKeys();
            }
        }
    }

    /// <summary>What the player reads.</summary>
    public string PlainText => KeyText.Fill(Source);

    public override void _EnterTree()
    {
        _source ??= Text;
        _bindings = ControlBindings.Current;
        _bindings.Changed += ShowKeys;
        ShowKeys();
    }

    public override void _ExitTree()
    {
        _bindings!.Changed -= ShowKeys;
        _bindings = null;
    }

    private void ShowKeys()
    {
        // Outside the tree it has no theme to take the colours from.
        if (_bindings == null)
        {
            return;
        }

        var box = GetThemeStylebox("panel", "HotkeyBadge") as StyleBoxFlat;
        string start = $"[table=1,center,center][cell bg=#{box?.BgColor.ToHtml()} border=#{box?.BorderColor.ToHtml()} padding=5,0,5,0][color=#{GetThemeColor("font_color", "BadgeLabel").ToHtml()}]";
        string text = KeyText.Fill(Escape(_source!), _bindings, label => $"{start}{Escape(label)}[/color][/cell][/table]");
        if (Text != text)
        {
            Text = text;
        }
    }

    private static string Escape(string text) => text.Replace("[", "[lb]");
}
