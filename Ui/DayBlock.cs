using System;
using Godot;
using mealy.Plans;

namespace mealy.Ui;

/// <summary>
/// One day in the week view: weekday | dd/mm on a header band, then its meals with a divider between each, or
/// "+ Plan this day". Today is highlighted by its colour (D18).
/// Read-only: a click or ui_accept raises <see cref="Pressed"/>, which opens the day editor.
/// </summary>
public partial class DayBlock : PanelContainer
{
    private static readonly PackedScene MealScene = GD.Load<PackedScene>("res://Ui/DayMeal.tscn");

    private Control _band = null!;
    private Label _weekday = null!;
    private Label _date = null!;
    private Container _meals = null!;
    private Label _empty = null!;

    public event Action? Pressed;

    public DateOnly Date { get; private set; }

    public override void _Ready()
    {
        _band = GetNode<Control>("%Band");
        _weekday = GetNode<Label>("%Weekday");
        _date = GetNode<Label>("%Date");
        _meals = GetNode<Container>("%Meals");
        _empty = GetNode<Label>("%Empty");
        FocusEntered += QueueRedraw;
        FocusExited += QueueRedraw;
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true } || e.IsActionPressed("ui_accept"))
        {
            AcceptEvent();
            Pressed?.Invoke();
        }
    }

    // A PanelContainer draws no focus style of its own.
    public override void _Draw()
    {
        if (HasFocus())
            DrawStyleBox(GetThemeStylebox("focus"), new Rect2(Vector2.Zero, Size));
    }

    public void ShowDay(DateOnly date, Plan? plan)
    {
        Date = date;
        var today = date == PlanDates.Today;
        ThemeTypeVariation = today ? "DayToday" : "Day";
        _band.ThemeTypeVariation = today ? "DayTodayHeader" : "DayHeader";
        _weekday.Text = PlanDates.Weekday(date);
        _date.Text = PlanDates.Numeric(date);
        var planned = plan is { Meals.Count: > 0 };
        TooltipText = planned ? "Edit this day" : "Plan this day";

        foreach (var child in _meals.GetChildren())
        {
            _meals.RemoveChild(child);
            child.QueueFree();
        }
        foreach (var meal in plan?.Meals ?? [])
        {
            if (_meals.GetChildCount() > 0)
                _meals.AddChild(new HSeparator { MouseFilter = MouseFilterEnum.Ignore });
            var view = MealScene.Instantiate<DayMeal>();
            _meals.AddChild(view);
            view.ShowMeal(meal);
        }
        _meals.Visible = planned;
        _empty.Visible = !planned;
    }
}
