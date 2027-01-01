using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using NexusClash.Factions.Rules;
using NexusClash.Match;
using NexusClash.Simulation;
using NexusClash.Simulation.Definitions;
using NexusClash.Simulation.Views;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.RuleStates;

/// <summary>
/// One Rule state of a Side, authored in rule_state_entry.tscn: whose it is, what it is, the time left, how far
/// it is, and for the Side's own player the button that opens its choice. Every word and icon comes from the
/// Faction's <see cref="RuleDefinition"/>.
/// </summary>
public sealed partial class RuleStateEntry : VBoxContainer
{
    [Export] private Label _sideLabel = null!;
    [Export] private TextureRect _icon = null!;
    [Export] private Label _title = null!;
    [Export] private Label _time = null!;
    [Export] private Label _detail = null!;
    [Export] private UiButton _chooseButton = null!;

    private RuleStateView? _state;
    private RuleDefinition? _rule;

    /// <summary>Raised when the player asks for the choices of this state.</summary>
    public event Action? ChoiceRequested;

    /// <summary>Whose state it is; empty for one's own.</summary>
    public string SideText => _sideLabel.Visible ? _sideLabel.Text : string.Empty;
    public string TitleText => _title.Text;
    public string TimeText => _time.Visible ? _time.Text : string.Empty;
    public string DetailText => _detail.Visible ? _detail.Text : string.Empty;
    public Texture2D? Icon => _icon.Visible ? _icon.Texture : null;
    public UiButton ChooseButton => _chooseButton;

    public override void _Ready() => UiKit.AddTooltip(this, Tooltip);

    /// <summary>Shows <paramref name="state"/> of <paramref name="side"/>, as one's own or as another Side's.</summary>
    public void ShowState(RuleStateView state, RuleDefinition? rule, SideId side, bool isOwn)
    {
        _state = state;
        _rule = rule;
        RuleStatusDefinition? status = rule?.StatusOf(state.Status);
        RuleSubjectDefinition? subject = rule?.SubjectOf(state.Subject);

        UiKit.SetActive(_sideLabel, !isOwn);
        if (!isOwn)
        {
            UiKit.SetText(_sideLabel, SideNames.Of(side));
            _sideLabel.SelfModulate = UiTheme.SideInk(SidePaletteResource.Default.Of(side).Colour);
        }

        UiKit.SetText(_title, TitleOf(state, status, subject));
        string variation = (status?.Tone switch
        {
            RuleTone.Good => UiTextStyle.SmallBoldGood,
            RuleTone.Bad => UiTextStyle.SmallBoldBad,
            _ => UiTextStyle.SmallBold,
        }).Variation;
        if (_title.ThemeTypeVariation != variation)
        {
            _title.ThemeTypeVariation = variation;
        }

        Texture2D? icon = status?.Icon ?? subject?.Icon;
        UiKit.SetActive(_icon, icon != null);
        _icon.Texture = icon;
        UiKit.SetActive(_time, state.SecondsLeft != null);
        UiKit.SetText(_time, state.SecondsLeft is float seconds ? FormatTime(seconds) : string.Empty);

        bool mayChoose = isOwn && state.CanChoose && state.Choices.Count > 0;
        UiKit.SetActive(_chooseButton, mayChoose);
        _chooseButton.Text = status?.ChoicePrompt is { Length: > 0 } prompt ? prompt : "Choose";
        string detail = DetailOf(state, rule, status, mayChoose);
        UiKit.SetActive(_detail, detail.Length > 0);
        UiKit.SetText(_detail, detail);
    }

    /// <summary>Connected to the button in rule_state_entry.tscn.</summary>
    public void OnChoosePressed() => ChoiceRequested?.Invoke();

    public TooltipContent Tooltip()
    {
        if (_state == null)
        {
            return new TooltipContent();
        }

        string[] texts = [_rule?.StatusOf(_state.Status) is { } status ? _rule.Describe(status) : string.Empty, _rule?.SubjectOf(_state.Subject)?.Describe() ?? string.Empty];
        return new TooltipContent { Title = _title.Text, Body = string.Join("\n", texts.Where(text => text.Length > 0)) };
    }

    /// <summary>"1:05".</summary>
    private static string FormatTime(float seconds)
    {
        // A tick is a third of a tenth of a second, so what is left of one is rounding.
        int whole = Mathf.CeilToInt(seconds - 0.001f);
        return $"{whole / 60}:{whole % 60:00}";
    }

    private static string TitleOf(RuleStateView state, RuleStatusDefinition? status, RuleSubjectDefinition? subject)
    {
        string about = subject?.DisplayName ?? state.Subject?.Value ?? string.Empty;
        return status == null ? about : status.Title.Replace(RuleStatusDefinition.SubjectPlaceholder, about);
    }

    private static string DetailOf(RuleStateView state, RuleDefinition? rule, RuleStatusDefinition? status, bool mayChoose)
    {
        List<string> lines = [.. state.Measures.Select(measure => rule?.MeasureOf(measure.Kind)?.Format(measure) ?? $"{measure.Amount}/{measure.Goal}")];
        if (state.Choices.Count > 0 && !mayChoose)
        {
            lines.Add(string.Join(", ", state.Choices.Select(choice => rule?.SubjectOf(choice)?.DisplayName ?? choice.Value)));
            if (!state.CanChoose && status?.ChoiceBlocked is { Length: > 0 } blocked)
            {
                lines.Add(blocked);
            }
        }

        return string.Join("\n", lines);
    }
}
