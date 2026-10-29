using System;

namespace mealy.Dishes;

public class DishCategory(
    Guid id, string name)
    : IEntity
{
    public Guid Id { get; } = id;
    public string Name { get; } = name;
}