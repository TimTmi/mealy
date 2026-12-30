using System;
using System.Linq;
using Godot;
using mealy.Dishes;

namespace mealy.Ui;

/// <summary>
/// A dish's info, shown in a dropdown (D19): rows of icon, label and value on the right for its category and when it
/// was last eaten, a divider, then its ingredients by ingredient category (category icon, name, amount). Used by the
/// dish tile (<see cref="DishRow"/>) and the day editor's dish lines (<see cref="MealDishLine"/>).
/// </summary>
public partial class DishDetails : VBoxContainer
{
    private Label _category = null!;
    private Label _eaten = null!;
    private GridContainer _amounts = null!;
    private Label _noIngredients = null!;

    public override void _Ready()
    {
        _category = GetNode<Label>("%Category");
        _eaten = GetNode<Label>("%Eaten");
        _amounts = GetNode<GridContainer>("%Amounts");
        _noIngredients = GetNode<Label>("%NoIngredients");
    }

    /// <param name="lastEaten">Its latest plan date up to today; null if never planned (D19).</param>
    public void ShowDish(Dish dish, DateOnly? lastEaten)
    {
        _category.Text = dish.Category.Name;
        _eaten.Text = lastEaten is { } date ? PlanDates.Full(date) : "Never";
        ShowAmounts(dish);
    }

    // One row per ingredient, grouped by ingredient category (by name, then the ingredient's name; the dish keeps its
    // own order): the category's icon, the ingredient's name, then the amount right-aligned and muted.
    private void ShowAmounts(Dish dish)
    {
        foreach (var child in _amounts.GetChildren())
        {
            _amounts.RemoveChild(child);
            child.QueueFree();
        }

        var sorted = dish.Ingredients
            .OrderBy(i => i.Ingredient.Category.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(i => i.Ingredient.Name, StringComparer.CurrentCultureIgnoreCase);
        foreach (var item in sorted)
        {
            var category = item.Ingredient.Category;
            // Kept visible without an icon: a hidden cell would shift the grid's columns.
            _amounts.AddChild(new TextureRect
            {
                Texture = LookupStyle.IconOf(category.Icon),
                SelfModulate = LookupStyle.ColorOf(category.Color) ?? Colors.White,
                CustomMinimumSize = new Vector2(16, 16),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            });
            _amounts.AddChild(new Label
            {
                Text = item.Ingredient.Name,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            });
            _amounts.AddChild(new Label
            {
                Text = $"{AmountText.Format(item.Amount)} {item.Ingredient.Unit.Name}",
                ThemeTypeVariation = "MutedLabel",
                HorizontalAlignment = HorizontalAlignment.Right,
            });
        }

        _amounts.Visible = dish.Ingredients.Count > 0;
        _noIngredients.Visible = dish.Ingredients.Count == 0;
    }
}
