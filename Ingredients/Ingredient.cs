namespace mealy.Ingredients;

public class Ingredient(
    string id, string name, Unit unit, IngredientCategory category)
{
    public string Id { get; } = id;
    public string Name { get; } = name;
    public Unit Unit { get; } = unit;
    public IngredientCategory Category { get; } = category;
}