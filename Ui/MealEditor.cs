using System;
using Godot;
using mealy.Plans;

namespace mealy.Ui;

/// <summary>
/// One meal in the day editor, tinted in its type's colour (D14): its dishes, each marked leftover or removed in
/// place, "Add dishes" (asks for the dish picker) and remove the meal. Edits its <see cref="MealDraft"/> directly.
/// </summary>
public partial class MealEditor : PanelContainer
{
    private static readonly PackedScene LineScene = GD.Load<PackedScene>("res://Ui/MealDishLine.tscn");

    private Container _lines = null!;
    private Label _empty = null!;
    private Button _addDishes = null!;

    public event Action? PickRequested;
    public event Action? RemoveRequested;

    public MealDraft Meal { get; private set; } = null!;

    public override void _Ready()
    {
        _lines = GetNode<Container>("%Lines");
        _empty = GetNode<Label>("%Empty");
        _addDishes = GetNode<Button>("%AddDishes");
        _addDishes.Pressed += () => PickRequested?.Invoke();
        GetNode<Button>("%Remove").Pressed += () => RemoveRequested?.Invoke();
    }

    public void ShowMeal(MealDraft meal)
    {
        Meal = meal;
        LookupStyle.Tint(this, meal.Type.Color);
        LookupStyle.ShowIcon(GetNode<Control>("%IconBox"), GetNode<TextureRect>("%Icon"), meal.Type.Icon, meal.Type.Color);
        GetNode<Label>("%Type").Text = meal.Type.Name;
        GetNode<Button>("%Remove").TooltipText = $"Remove {meal.Type.Name}";

        foreach (var child in _lines.GetChildren())
        {
            _lines.RemoveChild(child);
            child.QueueFree();
        }
        foreach (var item in meal.Dishes)
            AddLine(item);
        UpdateEmpty();
    }

    public void FocusAddDishes() => _addDishes.GrabFocus();

    private void AddLine(MealDish item)
    {
        var line = LineScene.Instantiate<MealDishLine>();
        _lines.AddChild(line);
        line.ShowDish(item);
        line.LeftoverToggled += leftover =>
        {
            var index = Meal.Dishes.IndexOf(line.Item);
            line.Item = Meal.Dishes[index] = new MealDish(line.Item.Dish, leftover);
        };
        line.RemoveRequested += () =>
        {
            Meal.Dishes.Remove(line.Item);
            // Hidden, not removed: this runs inside the line's own button signal.
            line.Hide();
            line.QueueFree();
            UpdateEmpty();
            _addDishes.GrabFocus();
        };
    }

    private void UpdateEmpty() => _empty.Visible = Meal.Dishes.Count == 0;
}
