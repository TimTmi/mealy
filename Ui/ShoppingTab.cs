using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using mealy.Shopping;

namespace mealy.Ui;

/// <summary>
/// The Shopping screen (D20): chips pick the planned days to shop for, from tomorrow on (or today, if included) or
/// between two picked days, and the card lists what they need by ingredient category, to tick off. Starts on the
/// next 7 days. The week view can open it on its week, which then gets a chip of its own. Reloads whenever it becomes visible.
/// </summary>
public partial class ShoppingTab : VBoxContainer
{
    private enum Mode { Today, NextWeek, NextDays, Custom, OnDay, WholePlan, PlanWeek }

    private static readonly PackedScene RowScene = GD.Load<PackedScene>("res://Ui/ShoppingRow.tscn");

    private readonly Dictionary<Mode, Button> _chips = [];
    private Control _daysBox = null!;
    private LineEdit _days = null!;
    private Control _customBox = null!;
    private Button _from = null!;
    private Button _to = null!;
    private CheckBox _includeToday = null!;
    private DayCalendar _calendar = null!;
    private Control _divider = null!;
    private Label _range = null!;
    private Button _copy = null!;
    private Label _empty = null!;
    private Container _rows = null!;

    private Mode _mode = Mode.NextWeek;
    private int _dayCount = 14;
    private DateRange _custom;
    private DateOnly _day;
    private DateOnly _monday;
    private DateRange _shown;
    private IReadOnlyList<ShoppingItem> _items = [];

    private App App => (App)GetTree().CurrentScene;

    public override void _Ready()
    {
        _daysBox = GetNode<Control>("%NextDays");
        _days = GetNode<LineEdit>("%Days");
        _customBox = GetNode<Control>("%Custom");
        _from = GetNode<Button>("%From");
        _to = GetNode<Button>("%To");
        _includeToday = GetNode<CheckBox>("%IncludeToday");
        _calendar = GetNode<DayCalendar>("%Calendar");
        _divider = GetNode<Control>("List/Layout/Header/Divider");
        _range = GetNode<Label>("%Range");
        _copy = GetNode<Button>("%Copy");
        _empty = GetNode<Label>("%Empty");
        _rows = GetNode<Container>("%Rows");

        foreach (var mode in Enum.GetValues<Mode>().Where(m => m is not (Mode.NextDays or Mode.Custom)))
        {
            var chip = GetNode<Button>($"%{mode}");
            chip.Pressed += () => Select(mode);
            _chips[mode] = chip;
        }

        _chips[Mode.OnDay].Pressed += () => _calendar.Open(_chips[Mode.OnDay], _day, PlanDates.Today, day =>
        {
            _day = day;
            Reload();
        });

        // Clicking beside the dates picks the range as it is.
        _customBox.GuiInput += e =>
        {
            if (IsClick(e))
                Select(Mode.Custom);
        };
        // Selecting first also repairs dates that have gone by.
        _from.Pressed += () =>
        {
            Select(Mode.Custom);
            _calendar.Open(_from, _custom.From, PlanDates.Today, day =>
            {
                _custom = _custom.StartingOn(day);
                Reload();
            });
        };
        _to.Pressed += () =>
        {
            Select(Mode.Custom);
            _calendar.Open(_to, _custom.To, _custom.From, day =>
            {
                _custom = _custom with { To = day };
                Reload();
            });
        };
        _includeToday.Toggled += _ => Reload();

        // Tabbing through the field doesn't pick it; a click, typing or Enter does.
        _daysBox.GuiInput += e =>
        {
            if (!IsClick(e))
                return;
            _days.GrabFocus();
            Select(Mode.NextDays);
        };
        _days.GuiInput += e =>
        {
            if (IsClick(e))
                Select(Mode.NextDays);
        };
        _days.TextChanged += TypeDays;
        _days.TextSubmitted += _ =>
        {
            ShowDays();
            Select(Mode.NextDays);
        };
        _days.FocusExited += ShowDays;
        _copy.Pressed += Copy;

        // Also fires when an ancestor is shown or hidden.
        VisibilityChanged += () =>
        {
            if (IsVisibleInTree())
                Reload();
        };
        if (IsVisibleInTree())
            Reload();
    }

    /// <summary>Shows what is left of the week starting on <paramref name="monday"/>.</summary>
    public void ShowWeek(DateOnly monday)
    {
        _monday = monday;
        _mode = Mode.PlanWeek;
        Reload();
    }

    private static bool IsClick(InputEvent e) =>
        e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true };

    private void Select(Mode mode)
    {
        _mode = mode;
        Reload();
    }

    // Applies the count as it is typed; while it is empty or 0 the last one stands, and leaving the field shows it.
    private void TypeDays(string text)
    {
        var digits = string.Concat(text.Where(char.IsAsciiDigit));
        if (digits != text)
        {
            var caret = _days.CaretColumn;
            _days.Text = digits;
            _days.CaretColumn = Math.Min(caret, digits.Length);
        }

        if (int.TryParse(digits, out var days) && days > 0)
        {
            _dayCount = days;
            Select(Mode.NextDays);
        }
    }

    private void ShowDays() => _days.Text = $"{_dayCount}";

    private void Reload()
    {
        var today = PlanDates.Today;
        var week = DateRange.RestOfWeek(today, _monday); // empty until the week view opened one
        if (_mode == Mode.PlanWeek && week.IsEmpty)
            _mode = Mode.NextWeek; // the week ended while the app stayed open

        var lastPlanned = App.Plans.LastDate();
        // Not picked yet, or gone by.
        _custom = _custom.UpcomingOrNextWeek(today);
        if (_day < today)
            _day = today.AddDays(1);

        var includeToday = _includeToday.ButtonPressed;
        _shown = _mode switch
        {
            Mode.NextDays => DateRange.NextDays(today, _dayCount, includeToday),
            Mode.Custom => _custom,
            Mode.WholePlan => DateRange.Until(today, lastPlanned ?? today.AddDays(-1), includeToday),
            Mode.PlanWeek => week,
            Mode.Today => DateRange.Single(today),
            Mode.OnDay => DateRange.Single(_day),
            _ => DateRange.NextDays(today, 7, includeToday),
        };

        foreach (var (mode, chip) in _chips)
            chip.SetPressedNoSignal(mode == _mode);
        ShowPressed(_daysBox, _mode == Mode.NextDays);
        ShowPressed(_customBox, _mode == Mode.Custom);
        _from.Text = PlanDates.ShortDay(_custom.From);
        _to.Text = PlanDates.ShortDay(_custom.To);
        _chips[Mode.PlanWeek].Visible = !week.IsEmpty;
        _chips[Mode.PlanWeek].Text = $"Week {PlanDates.Numeric(_monday)} – {PlanDates.Numeric(week.To)}";
        // The others say themselves whether today is in them.
        _includeToday.Visible = _mode is not (Mode.Today or Mode.Custom or Mode.OnDay or Mode.PlanWeek);
        _range.Text = _shown.IsEmpty ? "" : PlanDates.Range(_shown.From, _shown.To);

        _divider.Visible = !_shown.IsEmpty;

        _items = App.Shopping.GetItems(_shown);
        _empty.Text = _shown.IsEmpty ? includeToday ? "Nothing is planned from today on." : "Nothing is planned after today." : "Nothing to buy for these days.";
        _empty.Visible = _items.Count == 0;
        _copy.Disabled = _items.All(i => i.IsBought);
        BuildRows();
    }

    /// <summary>Makes a chip that is a panel look pressed or not.</summary>
    private static void ShowPressed(Control box, bool pressed)
    {
        box.ThemeTypeVariation = pressed ? "ChipBoxPressed" : "ChipBox";
        foreach (var label in box.GetNode("Layout").GetChildren().OfType<Label>())
            label.ThemeTypeVariation = pressed ? "OnAccentLabel" : "MutedLabel";
    }

    private void BuildRows()
    {
        foreach (var child in _rows.GetChildren())
        {
            _rows.RemoveChild(child);
            child.QueueFree();
        }

        foreach (var category in _items.GroupBy(i => i.Ingredient.Category.Id))
        {
            if (_rows.GetChildCount() > 0)
                _rows.AddChild(new HSeparator());
            _rows.AddChild(new TileHeading(category.First().Ingredient.Category.Name));
            foreach (var item in category)
            {
                var row = RowScene.Instantiate<ShoppingRow>();
                _rows.AddChild(row);
                row.ShowItem(item);
                row.BoughtToggled += bought => SetBought(row, bought);
            }
        }
    }

    // Updates the tile in place, so it keeps its focus and the list its scroll.
    private void SetBought(ShoppingRow row, bool bought)
    {
        App.Shopping.SetBought(_shown, row.IngredientId, bought);
        _items = App.Shopping.GetItems(_shown);
        row.ShowItem(_items.Single(i => i.Ingredient.Id == row.IngredientId));
        _copy.Disabled = _items.All(i => i.IsBought);
    }

    private async void Copy()
    {
        DisplayServer.ClipboardSet(ShoppingText.Format(_items));
        _copy.Text = "Copied";
        await ToSignal(GetTree().CreateTimer(2), SceneTreeTimer.SignalName.Timeout);
        _copy.Text = "Copy";
    }
}
