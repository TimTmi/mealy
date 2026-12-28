using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;

namespace mealy.Repositories;

/// <summary>A lookup table that also stores a colour key and an icon key (D14, schema v5).</summary>
public abstract class StyledLookupRepository<T>(Database db) : LookupRepository<T>(db)
    where T : IStyledLookup
{
    protected abstract T Create(Guid id, string name, string? color, string? icon);

    protected sealed override IReadOnlyList<string> Columns => ["name", "color", "icon"];

    protected sealed override T Read(SqliteDataReader row) =>
        Create(row.GetGuid(0), row.GetString(1), TextOrNull(row, 2), TextOrNull(row, 3));

    protected sealed override IReadOnlyList<object?> Values(T entity) => [entity.Name, entity.Color, entity.Icon];

    private static string? TextOrNull(SqliteDataReader row, int column) =>
        row.IsDBNull(column) ? null : row.GetString(column);
}
