using System;

namespace mealy.Ingredients;

public class Unit(
    Guid id, string name)
    : IEntity
{
    public Guid Id { get; } = id;
    public string Name { get; } = name;
}