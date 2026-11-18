using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Data.Sqlite;

namespace mealy.Repositories;

/// <summary>Repository for an id + unique name lookup table (units, categories, meal types).</summary>
public abstract class LookupRepository<T>(Database db) : IRepository<T>
    where T : IEntity
{
    protected abstract string Table { get; }
    protected abstract T Create(Guid id, string name);
    protected abstract string NameOf(T entity);

    public IReadOnlyList<T> GetAll() =>
        db.Query($"SELECT id, name FROM {Table} ORDER BY name", Map);

    public T? GetById(Guid id) =>
        db.Query($"SELECT id, name FROM {Table} WHERE id = $id", Map, ("$id", id)).SingleOrDefault();

    public void Upsert(T entity)
    {
        try
        {
            db.Execute(
                $"""
                INSERT INTO {Table} (id, name) VALUES ($id, $name)
                ON CONFLICT (id) DO UPDATE SET name = excluded.name
                """,
                ("$id", entity.Id), ("$name", NameOf(entity)));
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

    private T Map(SqliteDataReader row) => Create(row.GetGuid(0), row.GetString(1));
}
