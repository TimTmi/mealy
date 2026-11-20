using System;
using mealy.Plans;

namespace mealy.Repositories;

public sealed class MealTypeRepository(Database db) : LookupRepository<MealType>(db)
{
    protected override string Table => "meal_type";
    protected override MealType Create(Guid id, string name) => new(id, name);
    protected override string NameOf(MealType entity) => entity.Name;
}
