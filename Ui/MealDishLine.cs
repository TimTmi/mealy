using System;
using Godot;
using mealy.Plans;

namespace mealy.Ui;

/// <summary>
/// One dish in a meal in the day editor: its name in its category's icon (a tap there opens the dish's info,
/// <see cref="DishName"/>), a Leftover checkbox (D10), a minus that takes this one out and a plus that adds one more
/// of the dish.
/// </summary>
public partial class MealDishLine : HBoxContainer
{
    private Button _leftover = null!;
    private DishName _dish = null!;

    public event Action<bool>? LeftoverToggled;
    public event Action? AddRequested;
    public event Action? RemoveRequested;

    public MealDish Item { get; set; } = null!;

    public override void _Ready()
    {
        _leftover = GetNode<Button>("%Leftover");
        _leftover.Toggled += pressed => LeftoverToggled?.Invoke(pressed);
        GetNode<Button>("%Add").Pressed += () => AddRequested?.Invoke();
        GetNode<Button>("%Remove").Pressed += () => RemoveRequested?.Invoke();
        _dish = GetNode<DishName>("%Dish");
    }

    /// <param name="lastEaten">The dish's latest plan date up to today; null if never planned (D19).</param>
    public void ShowDish(MealDish item, DateOnly? lastEaten)
    {
        Item = item;
        _dish.ShowDish(item.Dish, lastEaten);
        _leftover.SetPressedNoSignal(item.IsLeftover);
    }
}
