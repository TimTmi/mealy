using System;
using System.Collections.Generic;
using System.Linq;
using mealy.Ingredients;
using Microsoft.Data.Sqlite;

namespace mealy.Repositories;

public sealed class IngredientRepository(
    Database db, IRepository<Unit> units, IRepository<IngredientCategory> categories)
    : IRepository<Ingredient>
{
    public IReadOnlyList<Ingredient> GetAll() => Load(null);

    public Ingredient? GetById(Guid id) => Load(id).SingleOrDefault();

    public void Upsert(Ingredient entity)
    {
        try
        {
            db.Execute(
                """
                INSERT INTO ingredient (id, name, unit_id, category_id) VALUES ($id, $name, $unit, $category)
                ON CONFLICT (id) DO UPDATE SET
                    name = excluded.name, unit_id = excluded.unit_id, category_id = excluded.category_id
                """,
                ("$id", entity.Id), ("$name", entity.Name), ("$unit", entity.Unit.Id), ("$category", entity.Category.Id));
        }
        catch (SqliteException e) when (SqliteErrors.IsUnique(e))
        {
            throw new DuplicateEntityException(nameof(Ingredient), e);
        }
    }

    public void Delete(Guid id)
    {
        try
        {
            db.Execute("DELETE FROM ingredient WHERE id = $id", ("$id", id));
        }
        catch (SqliteException e) when (SqliteErrors.IsForeignKey(e))
        {
            throw new EntityInUseException(nameof(Ingredient), id, e);
        }
    }

    private List<Ingredient> Load(Guid? id)
    {
        var rows = db.Query(
            $"SELECT id, name, unit_id, category_id FROM ingredient {(id is null ? "" : "WHERE id = $id")} ORDER BY name COLLATE NOCASE",
            r => (Id: r.GetGuid(0), Name: r.GetString(1), UnitId: r.GetGuid(2), CategoryId: r.GetGuid(3)),
            id is null ? [] : [("$id", id.Value)]);

        var unit = References.Resolver(units);
        var category = References.Resolver(categories);
        return rows.Select(r => new Ingredient(r.Id, r.Name, unit(r.UnitId), category(r.CategoryId))).ToList();
    }
}
