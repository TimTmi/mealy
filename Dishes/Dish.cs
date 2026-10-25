using System.Collections.Generic;

namespace mealy.Dishes;

public class Dish(
    string id, string name, IReadOnlyList<IngredientAmount> ingredients, DishCategory category)
{
    public string Id { get; } = id;
    public string Name { get; } = name;
    public IReadOnlyList<IngredientAmount> Ingredients { get; } = ingredients;
    public DishCategory Category { get; } = category;
}