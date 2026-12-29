using System;
using Godot;
using mealy.Plans;

namespace mealy.Ui;

/// <summary>One dish in a meal in the day editor: its name in its category's icon, a Leftover toggle (D10) and remove.</summary>
public partial class MealDishLine : HBoxContainer
{
    private Button _leftover = null!;

    public event Action<bool>? LeftoverToggled;
    public event Action? RemoveRequested;

    public MealDish Item { get; set; } = null!;

    public override void _Ready()
    {
        _leftover = GetNode<Button>("%Leftover");
        _leftover.Toggled += pressed => LeftoverToggled?.Invoke(pressed);
        GetNode<Button>("%Remove").Pressed += () => RemoveRequested?.Invoke();
    }

    public void ShowDish(MealDish item)
    {
        Item = item;
        var category = item.Dish.Category;
        LookupStyle.ShowIcon(GetNode<TextureRect>("%Icon"), category.Icon, category.Color);
        GetNode<Label>("%Name").Text = item.Dish.Name;
        _leftover.SetPressedNoSignal(item.IsLeftover);
    }
}
