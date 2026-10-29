using System;

namespace mealy.Ingredients;

public class IngredientCategory(
    Guid id, string name)
    : IEntity
{
    public Guid Id { get; } = id;
    public string Name { get; } = name;
}