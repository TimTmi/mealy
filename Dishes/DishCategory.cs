using System;

namespace mealy.Dishes;

public class DishCategory(
    Guid id, string name)
{
    public Guid Id { get; } = id;
    public string Name { get; } = name;
}