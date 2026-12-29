using System.Linq;
using Godot;
using mealy.Plans;

namespace mealy.Ui;

/// <summary>One meal in a week view day: its type's icon and name, then its dishes one per line, leftovers marked (D10).</summary>
public partial class DayMeal : HBoxContainer
{
    public void ShowMeal(Meal meal)
    {
        LookupStyle.ShowIcon(GetNode<TextureRect>("%Icon"), meal.Type.Icon, meal.Type.Color);
        GetNode<Label>("%Type").Text = meal.Type.Name;
        GetNode<Label>("%Dishes").Text = string.Join(
            "\n", meal.Dishes.Select(d => d.IsLeftover ? $"{d.Dish.Name} (leftover)" : d.Dish.Name));
    }
}
