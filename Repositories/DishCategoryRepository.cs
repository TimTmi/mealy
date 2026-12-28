using System;
using mealy.Dishes;

namespace mealy.Repositories;

public sealed class DishCategoryRepository(Database db) : StyledLookupRepository<DishCategory>(db)
{
    protected override string Table => "dish_category";
    protected override DishCategory Create(Guid id, string name, string? color, string? icon) => new(id, name, color, icon);
}
