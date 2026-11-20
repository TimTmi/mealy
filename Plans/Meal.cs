using System;
using System.Collections.Generic;
using mealy.Dishes;

namespace mealy.Plans;

public class Meal(
    Guid id, MealType type, IReadOnlyList<Dish> dishes)
    : IEntity
{
    public Guid  Id { get; } = id;
    public MealType Type { get; } = type;
    public IReadOnlyList<Dish> Dishes { get; } = dishes;
}