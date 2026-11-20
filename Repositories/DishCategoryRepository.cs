using System;
using mealy.Dishes;

namespace mealy.Repositories;

public sealed class DishCategoryRepository(Database db) : LookupRepository<DishCategory>(db)
{
    protected override string Table => "dish_category";
    protected override DishCategory Create(Guid id, string name) => new(id, name);
    protected override string NameOf(DishCategory entity) => entity.Name;
}
