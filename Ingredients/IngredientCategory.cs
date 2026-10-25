namespace mealy.Ingredients;

public class IngredientCategory(
    string id, string name)
{
    public string Id { get; } = id;
    public string Name { get; } = name;
}