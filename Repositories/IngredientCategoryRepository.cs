using System;
using mealy.Ingredients;

namespace mealy.Repositories;

public sealed class IngredientCategoryRepository(Database db) : StyledLookupRepository<IngredientCategory>(db)
{
    protected override string Table => "ingredient_category";
    protected override IngredientCategory Create(Guid id, string name, string? color, string? icon) => new(id, name, color, icon);
}
