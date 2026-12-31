using System;
using System.Collections.Generic;
using Godot;

namespace mealy.Ui;

/// <summary>
/// A month calendar in a popup, Monday first (D18), to pick one day. The arrows move it by a month; days before the
/// first allowed one can't be picked. Picking a day closes it.
/// </summary>
public partial class DayCalendar : PopupPanel
{
    private const int Cells = 6 * 7; // any month fits, so the popup keeps its size

    private Label _title = null!;
    private Button _previous = null!;
    private readonly List<Button> _cells = [];
    private DateOnly _month; // its first day
    private DateOnly _first;
    private DateOnly _picked;
    private Action<DateOnly>? _onPicked;

    public override void _Ready()
    {
        _title = GetNode<Label>("%Title");
        _previous = GetNode<Button>("%Previous");
        _previous.Pressed += () => ShowMonth(_month.AddMonths(-1));
        GetNode<Button>("%Next").Pressed += () => ShowMonth(_month.AddMonths(1));

        var grid = GetNode<GridContainer>("%Days");
        for (var i = 0; i < 7; i++)
        {
            grid.AddChild(new Label
            {
                Text = PlanDates.Weekday(PlanDates.WeekStart(PlanDates.Today).AddDays(i)),
                ThemeTypeVariation = "MutedLabel",
                HorizontalAlignment = HorizontalAlignment.Center,
            });
        }

        for (var i = 0; i < Cells; i++)
        {
            var index = i;
            var cell = new Button
            {
                ToggleMode = true,
                CustomMinimumSize = new Vector2(48, 48),
                ThemeTypeVariation = "CalendarDay",
            };
            cell.Pressed += () =>
            {
                Hide();
                _onPicked?.Invoke(PlanDates.WeekStart(_month).AddDays(index));
            };
            grid.AddChild(cell);
            _cells.Add(cell);
        }
    }

    /// <summary>Opens under <paramref name="anchor"/> on the month of the picked day.</summary>
    /// <param name="first">The first day that can be picked.</param>
    /// <param name="onPicked">Gets the day, once one is picked.</param>
    public void Open(Control anchor, DateOnly picked, DateOnly first, Action<DateOnly> onPicked)
    {
        _onPicked = onPicked;
        _picked = picked;
        _first = first;
        ShowMonth(picked);

        var position = anchor.GetScreenPosition() + new Vector2(0, anchor.Size.Y);
        var room = anchor.GetViewportRect().Size.X - GetContentsMinimumSize().X;
        position.X = Math.Max(0, Math.Min(position.X, room));
        Popup(new Rect2I((Vector2I)position, Vector2I.Zero));
        _cells[picked.DayNumber - PlanDates.WeekStart(_month).DayNumber].GrabFocus();
    }

    private void ShowMonth(DateOnly date)
    {
        _month = new DateOnly(date.Year, date.Month, 1);
        _title.Text = PlanDates.Month(_month);
        _previous.Disabled = _month <= _first;

        var start = PlanDates.WeekStart(_month);
        for (var i = 0; i < _cells.Count; i++)
        {
            var day = start.AddDays(i);
            var inMonth = day.Month == _month.Month;
            // Days of other months stay as blank cells: hiding them would shift the grid.
            _cells[i].Text = inMonth ? $"{day.Day}" : "";
            _cells[i].Disabled = !inMonth || day < _first;
            _cells[i].FocusMode = _cells[i].Disabled ? Control.FocusModeEnum.None : Control.FocusModeEnum.All;
            _cells[i].SetPressedNoSignal(inMonth && day == _picked);
        }
    }
}
