using System;
using Godot;
using NexusClash.Match;
using NexusClash.Heroes;
using NexusClash.Player;
using NexusClash.Simulation.Definitions;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.SelectionPanel;

/// <summary>
/// One of a Hero's abilities in the selection panel, authored in ability_button.tscn: its icon and key,
/// a shade that runs down with the cooldown, and a ring while it is aimed or on. A Passive one only informs.
/// </summary>
public sealed partial class AbilityButton : Node
{
    [Export] private UiButton _button = null!;
    [Export] private TextureRect _icon = null!;
    [Export] private UiHotkeyBadge _badge = null!;
    [Export] private Control _cooldown = null!;
    [Export] private Label _seconds = null!;
    [Export] private Control _ring = null!;
    [Export] private Label _bonus = null!;

    private AbilityDefinition? _ability;

    /// <summary>Raised when the player clicks the button of an ability they can use.</summary>
    public event Action<AbilitySlot>? Used;

    public AbilitySlot Slot { get; private set; }
    public UiButton Button => _button;
    public Texture2D? IconTexture => _icon.Texture;

    /// <summary>The seconds left on the cooldown as shown, or "-18" while 18 Goods are missing; empty when it can be used.</summary>
    public string CooldownText => _seconds.Visible ? _seconds.Text : string.Empty;

    /// <summary>"+20%" while a cast would be that much stronger, "+9" while the next hit does that much more; empty otherwise.</summary>
    public string BonusText => _bonus.Visible ? _bonus.Text : string.Empty;

    /// <summary>True while the ring shows that the ability is aimed or on.</summary>
    public bool IsLit => _ring.Visible;

    /// <summary>The ability it shows, as the match has it.</summary>
    public AbilityDefinition? Ability => _ability;

    public void Bind(AbilityDefinition ability, AbilitySlot slot, PaceDefinition? pace = null)
    {
        _ability = ability;
        Slot = slot;
        _icon.Texture = ability.Icon;
        Key key = ControlBindings.AbilityKey(slot);
        _badge.Visible = key != Key.None;
        _badge.Key = key != Key.None ? ControlBindings.KeyLabel(key) : string.Empty;
        UiKit.AddTooltip(_button, new TooltipContent
        {
            Title = ability.DisplayName,
            Hotkey = key != Key.None ? ControlBindings.KeyLabel(key) : null,
            Body = $"{ability.Describe(pace)}\n{KindText(ability)}",
        });
    }

    /// <summary>Shows the <paramref name="cooldown"/> seconds left, or how many Goods are <paramref name="missing"/> before that begins, and whether the ability <paramref name="isLit"/>; only the Hero's own player can click it.</summary>
    public void ShowState(float cooldown, int missing, bool isLit, bool isMine)
    {
        bool isCooling = cooldown > 0f || missing > 0;
        float share = missing > 0 ? 1f : _ability?.FullCooldown is > 0f and float full ? Mathf.Clamp(cooldown / full, 0f, 1f) : 0f;
        UiKit.SetActive(_cooldown, isCooling);
        _cooldown.AnchorTop = 1f - share;
        UiKit.SetActive(_seconds, isCooling);
        UiKit.SetText(_seconds, missing > 0 ? $"-{missing}" : Mathf.CeilToInt(cooldown).ToString());
        UiKit.SetActive(_ring, isLit);
        _button.Interactable = isMine && _ability is { Kind: not AbilityKind.Passive };
    }

    /// <summary>Shows how much stronger a cast would be now, 0.2 for 20%; nothing for a Passive one or one that cools down.</summary>
    public void ShowBonus(float bonus, float cooldown)
    {
        bool isShown = bonus > 0f && cooldown <= 0f && _ability is { Kind: not AbilityKind.Passive };
        UiKit.SetActive(_bonus, isShown);
        if (isShown)
        {
            UiKit.SetText(_bonus, $"+{Mathf.RoundToInt(bonus * 100f)}%");
        }
    }

    /// <summary>Shows on a Passive ability how much more the Hero's next hit does for the ones before it; nothing for 0.</summary>
    public void ShowHitBonus(int damage)
    {
        UiKit.SetActive(_bonus, damage > 0);
        if (damage > 0)
        {
            UiKit.SetText(_bonus, $"+{damage}");
        }
    }

    /// <summary>Connected to the button's pressed signal in ability_button.tscn.</summary>
    public void OnPressed() => Used?.Invoke(Slot);

    private static string KindText(AbilityDefinition ability) => ability.Kind switch
    {
        AbilityKind.Passive => ability.FullCooldown > 0f ? "Passive." : "Passive: always on.",
        AbilityKind.Active => $"Stays on until you turn it off. Cooldown {ability.CooldownSeconds:0} s after that.",
        _ => $"Cooldown {ability.CooldownSeconds:0} s.",
    };
}
