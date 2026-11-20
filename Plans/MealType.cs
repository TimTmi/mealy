using System;

namespace mealy.Plans;

public class MealType(
    Guid id, string name)
    : IEntity
{
    public Guid Id { get; } = id;
    public string Name { get; } = name;
}