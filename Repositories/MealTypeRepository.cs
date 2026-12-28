using System;
using mealy.Plans;

namespace mealy.Repositories;

public sealed class MealTypeRepository(Database db) : StyledLookupRepository<MealType>(db)
{
    protected override string Table => "meal_type";
    protected override MealType Create(Guid id, string name, string? color, string? icon) => new(id, name, color, icon);
}
