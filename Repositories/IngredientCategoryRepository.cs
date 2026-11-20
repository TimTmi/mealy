using System;
using mealy.Ingredients;

namespace mealy.Repositories;

public sealed class IngredientCategoryRepository(Database db) : LookupRepository<IngredientCategory>(db)
{
    protected override string Table => "ingredient_category";
    protected override IngredientCategory Create(Guid id, string name) => new(id, name);
    protected override string NameOf(IngredientCategory entity) => entity.Name;
}
