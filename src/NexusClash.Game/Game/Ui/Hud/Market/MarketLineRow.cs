using System;
using System.Globalization;
using System.Linq;
using Godot;
using NexusClash.Simulation.Economy;
using NexusClash.Ui.Kit;

namespace NexusClash.Ui.Hud.Market;

/// <summary>
/// One automatic line in a Good's panel, authored in market_line_row.tscn: a sentence with an amount and a price to type and a button
/// that starts and stops it. Enter, or leaving a field, changes a line that runs; Enter also starts one that doesn't.
/// </summary>
public sealed partial class MarketLineRow : Node
{
    private const int MaxAmount = 9999;

    [Export] private Control _root = null!;
    [Export] private LineEdit _amount = null!;
    [Export] private LineEdit _price = null!;
    [Export] private UiButton _toggle = null!;

    private (int Amount, Credits Price)? _running;
    private bool _isSubmitting;

    /// <summary>Raised with what the line should be from now on; null to stop it.</summary>
    public event Action<(int Amount, Credits Price)?>? Changed;

    public LineEdit AmountField => _amount;
    public LineEdit PriceField => _price;
    public UiButton ToggleButton => _toggle;
    public bool IsTyping => _amount.HasFocus() || _price.HasFocus();

    public override void _Ready()
    {
        foreach (LineEdit field in new[] { _amount, _price })
        {
            LineEdit each = field;
            each.TextChanged += _ => KeepNumber(each, allowDecimals: each == _price);
            each.TextSubmitted += _ => SubmitAndLeave(each);
            each.FocusEntered += () =>
            {
                each.Edit();
                each.SelectAll();
            };
            each.FocusExited += SubmitChange;
        }

        _toggle.Pressed += Toggle;
    }

    public void SetVisible(bool visible) => UiKit.SetActive(_root, visible);

    /// <summary>Shows another Good's line, or <paramref name="amount"/> and <paramref name="price"/> to start one from.</summary>
    public void Reset((int Amount, Credits Price)? running, int amount, Credits price)
    {
        _running = running;
        Write(running ?? (amount, price));
        ShowToggle();
    }

    /// <summary>Shows the line the Side has now. What the player typed stays until the line itself changes.</summary>
    public void ShowRunning((int Amount, Credits Price)? running)
    {
        if (running == _running)
        {
            return;
        }

        _running = running;
        if (running is (int, Credits) line && !IsTyping)
        {
            Write(line);
        }

        ShowToggle();
    }

    private void Toggle()
    {
        if (_running != null)
        {
            Changed?.Invoke(null);
        }
        else
        {
            Submit();
        }
    }

    private void Submit()
    {
        if (Typed() is (int, Credits) line)
        {
            Changed?.Invoke(line);
            return;
        }

        if (_running is (int, Credits) running)
        {
            Write(running);
        }
    }

    private void SubmitAndLeave(LineEdit field)
    {
        Submit();
        _isSubmitting = true;
        field.ReleaseFocus();
        _isSubmitting = false;
    }

    private void SubmitChange()
    {
        if (!_isSubmitting && _running is (int, Credits) running && Typed() != running)
        {
            Submit();
        }
    }

    private (int Amount, Credits Price)? Typed()
    {
        // Godot tells of a change only at the end of the frame, which may be after Enter.
        KeepNumber(_amount, allowDecimals: false);
        KeepNumber(_price, allowDecimals: true);
        return int.TryParse(_amount.Text, NumberStyles.None, CultureInfo.InvariantCulture, out int amount) && amount <= MaxAmount && CreditsText.Parse(_price.Text) is Credits price
            ? (amount, price)
            : null;
    }

    private void Write((int Amount, Credits Price) line)
    {
        _amount.Text = line.Amount.ToString(CultureInfo.InvariantCulture);
        _price.Text = CreditsText.Typed(line.Price);
    }

    private void ShowToggle()
    {
        _toggle.Text = _running != null ? "Stop" : "Start";
        _toggle.ThemeTypeVariation = _running != null ? UiStyles.HudSmallAmberButton : UiStyles.HudSmallButton;
    }

    private static void KeepNumber(LineEdit field, bool allowDecimals)
    {
        string text = string.Concat(field.Text.Where(letter => char.IsAsciiDigit(letter) || (allowDecimals && letter is '.' or ',')));
        if (text != field.Text)
        {
            int caret = field.CaretColumn - (field.Text.Length - text.Length);
            field.Text = text;
            field.CaretColumn = Mathf.Max(caret, 0);
        }
    }
}
