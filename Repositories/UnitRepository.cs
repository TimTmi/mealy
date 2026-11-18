using System;
using mealy.Ingredients;

namespace mealy.Repositories;

public sealed class UnitRepository(Database db) : LookupRepository<Unit>(db)
{
    protected override string Table => "unit";
    protected override Unit Create(Guid id, string name) => new(id, name);
    protected override string NameOf(Unit entity) => entity.Name;
}
