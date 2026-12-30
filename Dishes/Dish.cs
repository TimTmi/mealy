using System;
using System.Collections.Generic;

namespace mealy.Dishes;

public class Dish(
    Guid id, string name, IReadOnlyList<IngredientAmount> ingredients, DishCategory category, bool isFavorite = false)
    : IEntity
{
    public Guid Id { get; } = id;
    public string Name { get; } = name;
    public IReadOnlyList<IngredientAmount> Ingredients { get; } = ingredients;
    public DishCategory Category { get; } = category;
    public bool IsFavorite { get; } = isFavorite;
}
