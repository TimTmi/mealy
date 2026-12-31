using System;
using System.Linq;
using Godot;

namespace mealy.Ui;

/// <summary>
/// The chip "Next [7] days" with a number field in it, 1 to 999. A click, typing or Enter picks it; tabbing through
/// the field doesn't.
/// </summary>
public partial class DaysChip : ChipBox
{
    private LineEdit _field = null!;
    private int _days = 7;

    /// <summary>It was picked, maybe with another number in <see cref="Days"/>.</summary>
    public event Action? Picked;

    public int Days
    {
        get => _days;
        set
        {
            _days = value;
            ShowDays();
        }
    }

    public override void _Ready()
    {
        _field = GetNode<LineEdit>("%Days");
        ShowDays();

        GuiInput += e =>
        {
            if (!IsClick(e))
                return;
            _field.GrabFocus();
            Picked?.Invoke();
        };
        _field.GuiInput += e =>
        {
            if (IsClick(e))
                Picked?.Invoke();
        };
        _field.TextChanged += Type;
        _field.TextSubmitted += _ =>
        {
            ShowDays();
            Picked?.Invoke();
        };
        _field.FocusExited += ShowDays;
    }

    private static bool IsClick(InputEvent e) =>
        e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true };

    // Applies the count as it is typed; while it is empty or 0 the last one stands, and leaving the field shows it.
    private void Type(string text)
    {
        var digits = string.Concat(text.Where(char.IsAsciiDigit));
        if (digits != text)
        {
            var caret = _field.CaretColumn;
            _field.Text = digits;
            _field.CaretColumn = Math.Min(caret, digits.Length);
        }

        if (int.TryParse(digits, out var days) && days > 0)
        {
            _days = days;
            Picked?.Invoke();
        }
    }

    private void ShowDays() => _field.Text = $"{_days}";
}
