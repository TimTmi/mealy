using System;
using System.Collections.Generic;

namespace mealy.Plans;

public class Meal(
    Guid id, MealType type, IReadOnlyList<MealDish> dishes)
    : IEntity
{
    public Guid  Id { get; } = id;
    public MealType Type { get; } = type;
    public IReadOnlyList<MealDish> Dishes { get; } = dishes;
}