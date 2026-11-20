using System;

namespace mealy.Ingredients;

public class Ingredient(
    Guid id, string name, Unit unit, IngredientCategory category)
    : IEntity
{
    public Guid Id { get; } = id;
    public string Name { get; } = name;
    public Unit Unit { get; } = unit;
    public IngredientCategory Category { get; } = category;
}