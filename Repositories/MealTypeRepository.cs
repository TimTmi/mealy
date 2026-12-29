using System;
using mealy.Plans;

namespace mealy.Repositories;

/// <summary>Meal types in the order a day lists its meals (D18, schema v8).</summary>
public sealed class MealTypeRepository(Database db) : StyledLookupRepository<MealType>(db), IOrderedRepository<MealType>
{
    protected override string Table => "meal_type";
    protected override string PositionColumn => "position";
    protected override MealType Create(Guid id, string name, string? color, string? icon) => new(id, name, color, icon);

    public void Move(Guid id, int offset) => MoveRow(id, offset);
}
