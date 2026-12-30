using System;
using Godot;
using mealy.Dishes;

namespace mealy.Ui;

/// <summary>
/// A dish's name in its category's icon that a tap expands into the dish's info below it (<see cref="DishDetails"/>),
/// as on its tile in the Dishes tab (D19). The day editor's dish lines (<see cref="MealDishLine"/>) start with it.
/// </summary>
public partial class DishName : ExpandingRow
{
    private Control _dropdown = null!;
    private DishDetails _details = null!;

    public override void _Ready()
    {
        _dropdown = GetNode<Control>("%Dropdown");
        _details = GetNode<DishDetails>("%Details");
        base._Ready();
    }

    protected override Control Dropdown => _dropdown;

    /// <param name="lastEaten">Its latest plan date up to today; null if never planned (D19).</param>
    public void ShowDish(Dish dish, DateOnly? lastEaten)
    {
        LookupStyle.ShowIcon(GetNode<TextureRect>("%Icon"), dish.Category.Icon, dish.Category.Color);
        GetNode<Label>("%Name").Text = dish.Name;
        _details.ShowDish(dish, lastEaten);
    }
}
