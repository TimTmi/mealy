using System;
using System.Collections.Generic;

namespace mealy.Plans;

public class Plan(
    Guid id, DateOnly date, IReadOnlyList<Meal> meals)
    : IEntity
{
    public Guid Id { get; } = id;
    public DateOnly Date { get; } = date;
    public IReadOnlyList<Meal> Meals { get; } = meals;
}