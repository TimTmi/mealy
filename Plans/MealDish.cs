using mealy.Dishes;

namespace mealy.Plans;

/// <summary>A dish eaten in a meal. Leftovers were cooked for an earlier meal, so the shopping list skips them.</summary>
public class MealDish(
    Dish dish, bool isLeftover = false)
{
    public Dish Dish { get; } = dish;
    public bool IsLeftover { get; } = isLeftover;
}
