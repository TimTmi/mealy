using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Data.Sqlite;

namespace mealy.Repositories;

/// <summary>
/// Repository for an id + unique name lookup table (units, categories, meal types). Subclasses name the columns
/// after id (name first) and map them both ways, so a table may carry more than a name.
/// </summary>
public abstract class LookupRepository<T>(Database db) : IRepository<T>
    where T : IEntity
{
    protected abstract string Table { get; }

    /// <summary>The columns after id: <see cref="Read"/> finds them from index 1 on, <see cref="Values"/> gives them in order.</summary>
    protected virtual IReadOnlyList<string> Columns => ["name"];

    protected abstract T Read(SqliteDataReader row);
    protected abstract IReadOnlyList<object?> Values(T entity);

    private string Select => $"SELECT id, {string.Join(", ", Columns)} FROM {Table}";

    public IReadOnlyList<T> GetAll() => db.Query($"{Select} ORDER BY name", Read);

    public T? GetById(Guid id) => db.Query($"{Select} WHERE id = $id", Read, ("$id", id)).SingleOrDefault();

    public void Upsert(T entity)
    {
        var values = Values(entity);
        var parameters = Columns.Select((column, i) => ($"${column}", values[i]));
        try
        {
            db.Execute(
                $"""
                INSERT INTO {Table} (id, {string.Join(", ", Columns)}) VALUES ($id, {string.Join(", ", Columns.Select(c => $"${c}"))})
                ON CONFLICT (id) DO UPDATE SET {string.Join(", ", Columns.Select(c => $"{c} = excluded.{c}"))}
                """,
                [("$id", entity.Id), .. parameters]);
        }
        catch (SqliteException e) when (SqliteErrors.IsUnique(e))
        {
            throw new DuplicateEntityException(typeof(T).Name, e);
        }
    }

    public void Delete(Guid id)
    {
        try
        {
            db.Execute($"DELETE FROM {Table} WHERE id = $id", ("$id", id));
        }
        catch (SqliteException e) when (SqliteErrors.IsForeignKey(e))
        {
            throw new EntityInUseException(typeof(T).Name, id, e);
        }
    }
}
