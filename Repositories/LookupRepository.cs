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

    /// <summary>
    /// A column that orders the rows (then name): new rows go last, saving keeps a row's place, and
    /// <see cref="MoveRow"/> moves it. None orders by name.
    /// </summary>
    protected virtual string? PositionColumn => null;

    protected abstract T Read(SqliteDataReader row);
    protected abstract IReadOnlyList<object?> Values(T entity);

    private string Select => $"SELECT id, {string.Join(", ", Columns)} FROM {Table}";

    public IReadOnlyList<T> GetAll() =>
        db.Query($"{Select} ORDER BY {(PositionColumn is { } position ? $"{position}, " : "")}name", Read);

    public T? GetById(Guid id) => db.Query($"{Select} WHERE id = $id", Read, ("$id", id)).SingleOrDefault();

    public void Upsert(T entity)
    {
        var values = Values(entity);
        var parameters = Columns.Select((column, i) => ($"${column}", values[i]));
        // Only an insert sets the position (last); an update leaves it.
        var (positionColumn, positionValue) = PositionColumn is { } position
            ? ($", {position}", $", (SELECT coalesce(max({position}) + 1, 0) FROM {Table})")
            : ("", "");
        try
        {
            db.Execute(
                $"""
                INSERT INTO {Table} (id, {string.Join(", ", Columns)}{positionColumn})
                VALUES ($id, {string.Join(", ", Columns.Select(c => $"${c}"))}{positionValue})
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

    /// <summary>
    /// Moves a row <paramref name="offset"/> places along <see cref="PositionColumn"/> (negative = earlier),
    /// stopping at either end, and renumbers every row from 0. A missing id does nothing.
    /// </summary>
    protected void MoveRow(Guid id, int offset)
    {
        var position = PositionColumn ?? throw new InvalidOperationException($"{Table} has no order.");
        var ids = GetAll().Select(e => e.Id).ToList();
        var from = ids.IndexOf(id);
        if (from < 0)
            return;
        ids.RemoveAt(from);
        ids.Insert(Math.Clamp(from + offset, 0, ids.Count), id);

        using var transaction = db.Connection.BeginTransaction();
        for (var i = 0; i < ids.Count; i++)
            db.Execute($"UPDATE {Table} SET {position} = $position WHERE id = $id", ("$position", i), ("$id", ids[i]));
        transaction.Commit();
    }
}
