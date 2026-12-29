using System;
using System.Collections.Generic;
using mealy.Plans;

namespace mealy.Ui;

/// <summary>A meal being edited in the day editor: its id (kept from the saved plan), its type, and its dishes in order.</summary>
public sealed class MealDraft(Guid id, MealType type, List<MealDish> dishes)
{
    public Guid Id { get; } = id;
    public MealType Type { get; set; } = type;
    public List<MealDish> Dishes { get; } = dishes;
}
