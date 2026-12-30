using System;
using Godot;
using mealy.Plans;

namespace mealy.Ui;

/// <summary>
/// One dish in a meal in the day editor: its name in its category's icon, a Leftover toggle (D10), a minus that takes
/// this one out and a plus that adds one more of the dish. A tap opens the dish's info below it, as on its tile in the
/// Dishes tab (D19).
/// </summary>
public partial class MealDishLine : ExpandingRow
{
    private Button _leftover = null!;
    private Control _dropdown = null!;
    private DishDetails _details = null!;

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
        _dropdown = GetNode<Control>("%Dropdown");
        _details = GetNode<DishDetails>("%Details");
        base._Ready();
    }

    protected override Control Dropdown => _dropdown;

    /// <param name="lastEaten">The dish's latest plan date up to today; null if never planned (D19).</param>
    public void ShowDish(MealDish item, DateOnly? lastEaten)
    {
        Item = item;
        var category = item.Dish.Category;
        LookupStyle.ShowIcon(GetNode<TextureRect>("%Icon"), category.Icon, category.Color);
        GetNode<Label>("%Name").Text = item.Dish.Name;
        _leftover.SetPressedNoSignal(item.IsLeftover);
        _details.ShowDish(item.Dish, lastEaten);
    }
}
