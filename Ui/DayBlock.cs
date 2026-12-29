using System;
using Godot;
using mealy.Plans;

namespace mealy.Ui;

/// <summary>
/// One day in the week view: its date, then its meals, or "+ Plan this day". Today is highlighted and says so.
/// Read-only: a click or ui_accept raises <see cref="Pressed"/>, which opens the day editor.
/// </summary>
public partial class DayBlock : PanelContainer
{
    private static readonly PackedScene MealScene = GD.Load<PackedScene>("res://Ui/DayMeal.tscn");

    private Label _title = null!;
    private Container _meals = null!;
    private Label _empty = null!;

    public event Action? Pressed;

    public DateOnly Date { get; private set; }

    public override void _Ready()
    {
        _title = GetNode<Label>("%Title");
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
        _title.Text = today ? $"Today · {PlanDates.Day(date)}" : PlanDates.Day(date);
        var planned = plan is { Meals.Count: > 0 };
        TooltipText = planned ? "Edit this day" : "Plan this day";

        foreach (var child in _meals.GetChildren())
        {
            _meals.RemoveChild(child);
            child.QueueFree();
        }
        foreach (var meal in plan?.Meals ?? [])
        {
            var view = MealScene.Instantiate<DayMeal>();
            _meals.AddChild(view);
            view.ShowMeal(meal);
        }
        _meals.Visible = planned;
        _empty.Visible = !planned;
    }
}
