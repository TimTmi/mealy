using System;

namespace mealy.Ingredients;

public class IngredientCategory(
    Guid id, string name, string? color = null, string? icon = null)
    : IStyledLookup
{
    public Guid Id { get; } = id;
    public string Name { get; } = name;
    public string? Color { get; } = color;
    public string? Icon { get; } = icon;
}
