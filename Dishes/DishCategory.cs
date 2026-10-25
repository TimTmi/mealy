namespace mealy.Dishes;

public class DishCategory(
    string id, string name)
{
    public string Id { get; } = id;
    public string Name { get; } = name;
}