using System;
using System.Collections.Generic;
using System.Linq;
using mealy.Dishes;
using mealy.Ingredients;
using Microsoft.Data.Sqlite;

namespace mealy.Repositories;

/// <summary>Stores a dish together with its owned ingredient amounts (in order).</summary>
public sealed class DishRepository(
    Database db, IRepository<Ingredient> ingredients, IRepository<DishCategory> categories)
    : IRepository<Dish>
{
    public IReadOnlyList<Dish> GetAll() => Load(null);

    public Dish? GetById(Guid id) => Load(id).SingleOrDefault();

    public void Upsert(Dish entity)
    {
        using var transaction = db.Connection.BeginTransaction();
        try
        {
            db.Execute(
                """
                INSERT INTO dish (id, name, category_id, is_favorite) VALUES ($id, $name, $category, $favorite)
                ON CONFLICT (id) DO UPDATE SET
                    name = excluded.name, category_id = excluded.category_id, is_favorite = excluded.is_favorite
                """,
                ("$id", entity.Id), ("$name", entity.Name), ("$category", entity.Category.Id),
                ("$favorite", entity.IsFavorite));
        }
        catch (SqliteException e) when (SqliteErrors.IsUnique(e))
        {
            throw new DuplicateEntityException(nameof(Dish), e);
        }

        db.Execute("DELETE FROM dish_ingredient WHERE dish_id = $id", ("$id", entity.Id));
        for (var position = 0; position < entity.Ingredients.Count; position++)
        {
            var item = entity.Ingredients[position];
            db.Execute(
                """
                INSERT INTO dish_ingredient (dish_id, position, ingredient_id, amount)
                VALUES ($dish, $position, $ingredient, $amount)
                """,
                ("$dish", entity.Id), ("$position", position), ("$ingredient", item.Ingredient.Id),
                ("$amount", item.Amount));
        }

        transaction.Commit();
    }

    public void Delete(Guid id)
    {
        try
        {
            db.Execute("DELETE FROM dish WHERE id = $id", ("$id", id));
        }
        catch (SqliteException e) when (SqliteErrors.IsForeignKey(e))
        {
            throw new EntityInUseException(nameof(Dish), id, e);
        }
    }

    /// <summary>Marks the dish a favourite or not, leaving the rest of it as stored; a missing id does nothing.</summary>
    public void SetFavorite(Guid id, bool isFavorite) =>
        db.Execute("UPDATE dish SET is_favorite = $favorite WHERE id = $id", ("$id", id), ("$favorite", isFavorite));

    /// <summary>
    /// Each dish's latest plan date on or before <paramref name="day"/>, leftovers included (eating counts, D19).
    /// Dishes never planned by then are missing.
    /// </summary>
    public IReadOnlyDictionary<Guid, DateOnly> LastEaten(DateOnly day) =>
        db.Query(
            """
            SELECT md.dish_id, max(p.date) FROM meal_dish md
            JOIN meal m ON m.id = md.meal_id JOIN plan p ON p.id = m.plan_id
            WHERE p.date <= $day GROUP BY md.dish_id
            """,
            r => (Dish: r.GetGuid(0), Date: r.GetFieldValue<DateOnly>(1)),
            ("$day", day)).ToDictionary(r => r.Dish, r => r.Date);

    private List<Dish> Load(Guid? id)
    {
        (string, object?)[] parameters = id is null ? [] : [("$id", id.Value)];
        var dishes = db.Query(
            $"""
            SELECT id, name, category_id, is_favorite FROM dish
            {(id is null ? "" : "WHERE id = $id")} ORDER BY name COLLATE NOCASE
            """,
            r => (Id: r.GetGuid(0), Name: r.GetString(1), CategoryId: r.GetGuid(2), IsFavorite: r.GetBoolean(3)),
            parameters);
        var amounts = db.Query(
            $"""
            SELECT dish_id, ingredient_id, amount FROM dish_ingredient
            {(id is null ? "" : "WHERE dish_id = $id")} ORDER BY dish_id, position
            """,
            r => (DishId: r.GetGuid(0), IngredientId: r.GetGuid(1), Amount: r.GetDecimal(2)),
            parameters).ToLookup(a => a.DishId);

        var ingredient = References.Resolver(ingredients);
        var category = References.Resolver(categories);
        return dishes
            .Select(d => new Dish(
                d.Id,
                d.Name,
                amounts[d.Id].Select(a => new IngredientAmount(ingredient(a.IngredientId), a.Amount)).ToList(),
                category(d.CategoryId),
                d.IsFavorite))
            .ToList();
    }
}
