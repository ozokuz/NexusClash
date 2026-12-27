using System;
using Godot;
using NexusClash.App;
using NexusClash.Simulation.Economy;
using NexusClash.Ui.Hud.Market;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.MapEvents;

/// <summary>What a <see cref="BidRow"/> lets one offer.</summary>
/// <param name="Title">What the number is.</param>
/// <param name="Least">The least and the most that is taken.</param>
/// <param name="Start">Where it stands before the player touches it.</param>
/// <param name="Body">What sending it does, for the tooltip.</param>
/// <param name="Why">Why nothing can be offered now; empty when it can.</param>
public sealed record BidTerms(string Title, int Least, int Most, int Start, string Button, string Body, string Why, Action<Credits> Sent);

/// <summary>A number of Credits to offer at a Map event, authored in bid_row.tscn: two steps down, two up, and a button that sends it.</summary>
public sealed partial class BidRow : HBoxContainer
{
    [Export] private Label _title = null!;
    [Export] private Label _value = null!;
    [Export] private UiButton[] _steps = [];
    [Export] private int[] _stepCredits = [];
    [Export] private UiButton _send = null!;

    private BidTerms? _terms;
    private int? _chosen;

    /// <summary>The Credits it would send.</summary>
    public int Amount => _terms == null ? 0 : Math.Clamp(_chosen ?? _terms.Start, _terms.Least, Math.Max(_terms.Least, _terms.Most));

    public UiButton SendButton => _send;

    /// <summary>The buttons that change the number, from the largest step down to the largest up.</summary>
    public UiButton[] Steps => _steps;

    public override void _Ready()
    {
        for (int i = 0; i < _steps.Length; i++)
        {
            int step = _stepCredits[i];
            _steps[i].Text = step > 0 ? $"+{step}" : $"{step}";
            _steps[i].Pressed += () => Step(step);
        }

        UiKit.AddTooltip(_send, () => new TooltipContent { Title = _terms?.Button, Body = _terms?.Why.Length > 0 ? $"{_terms.Body}\n\n{_terms.Why}" : _terms?.Body });
    }

    public void Show(BidTerms terms)
    {
        ArgumentNullException.ThrowIfNull(terms);
        _terms = terms;
        UiKit.SetText(_title, terms.Title);
        UiKit.SetText(_value, CreditsText.Whole(Credits.Of(Amount)));
        _send.Text = terms.Button;
        _send.Interactable = terms.Why.Length == 0;
        foreach (UiButton step in _steps)
        {
            step.Interactable = terms.Why.Length == 0;
        }
    }

    private void Step(int credits)
    {
        if (_terms != null)
        {
            NexusClashAudio.PlayCue(this, AudioCue.UiClick);
            _chosen = Math.Clamp(Amount + credits, _terms.Least, Math.Max(_terms.Least, _terms.Most));
            Show(_terms);
        }
    }

    private void OnSendPressed() => _terms?.Sent(Credits.Of(Amount));
}
