using System.Collections.Generic;
using mealy.Ingredients;
using Microsoft.Data.Sqlite;

namespace mealy.Repositories;

public sealed class UnitRepository(Database db) : LookupRepository<Unit>(db)
{
    protected override string Table => "unit";
    protected override Unit Read(SqliteDataReader row) => new(row.GetGuid(0), row.GetString(1));
    protected override IReadOnlyList<object?> Values(Unit entity) => [entity.Name];
}
