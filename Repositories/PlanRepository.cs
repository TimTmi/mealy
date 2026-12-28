using System;
using System.Collections.Generic;
using System.Linq;
using mealy.Dishes;
using mealy.Plans;
using Microsoft.Data.Sqlite;

namespace mealy.Repositories;

/// <summary>Stores a plan together with its owned meals and each meal's dish list (in order, with leftover flags).</summary>
public sealed class PlanRepository(Database db, IRepository<MealType> mealTypes, IRepository<Dish> dishes)
    : IRepository<Plan>
{
    public IReadOnlyList<Plan> GetAll() => Load(null);

    public Plan? GetById(Guid id) => Load(id).SingleOrDefault();

    public void Upsert(Plan entity)
    {
        using var transaction = db.Connection.BeginTransaction();
        try
        {
            db.Execute(
                "INSERT INTO plan (id, date) VALUES ($id, $date) ON CONFLICT (id) DO UPDATE SET date = excluded.date",
                ("$id", entity.Id), ("$date", entity.Date));
        }
        catch (SqliteException e) when (SqliteErrors.IsUnique(e))
        {
            throw new DuplicateEntityException(nameof(Plan), e);
        }

        // Cascades to meal_dish.
        db.Execute("DELETE FROM meal WHERE plan_id = $id", ("$id", entity.Id));
        for (var mealPosition = 0; mealPosition < entity.Meals.Count; mealPosition++)
        {
            var meal = entity.Meals[mealPosition];
            db.Execute(
                "INSERT INTO meal (id, plan_id, position, meal_type_id) VALUES ($id, $plan, $position, $type)",
                ("$id", meal.Id), ("$plan", entity.Id), ("$position", mealPosition), ("$type", meal.Type.Id));
            for (var dishPosition = 0; dishPosition < meal.Dishes.Count; dishPosition++)
            {
                var mealDish = meal.Dishes[dishPosition];
                db.Execute(
                    """
                    INSERT INTO meal_dish (meal_id, position, dish_id, is_leftover)
                    VALUES ($meal, $position, $dish, $leftover)
                    """,
                    ("$meal", meal.Id), ("$position", dishPosition), ("$dish", mealDish.Dish.Id),
                    ("$leftover", mealDish.IsLeftover));
            }
        }

        transaction.Commit();
    }

    public void Delete(Guid id) => db.Execute("DELETE FROM plan WHERE id = $id", ("$id", id));

    private List<Plan> Load(Guid? id)
    {
        (string, object?)[] parameters = id is null ? [] : [("$id", id.Value)];
        var plans = db.Query(
            $"SELECT id, date FROM plan {(id is null ? "" : "WHERE id = $id")} ORDER BY date",
            r => (Id: r.GetGuid(0), Date: r.GetFieldValue<DateOnly>(1)),
            parameters);
        var meals = db.Query(
            $"""
            SELECT id, plan_id, meal_type_id FROM meal
            {(id is null ? "" : "WHERE plan_id = $id")} ORDER BY plan_id, position
            """,
            r => (Id: r.GetGuid(0), PlanId: r.GetGuid(1), TypeId: r.GetGuid(2)),
            parameters).ToLookup(m => m.PlanId);
        var mealDishes = db.Query(
            $"""
            SELECT md.meal_id, md.dish_id, md.is_leftover FROM meal_dish md JOIN meal m ON m.id = md.meal_id
            {(id is null ? "" : "WHERE m.plan_id = $id")} ORDER BY md.meal_id, md.position
            """,
            r => (MealId: r.GetGuid(0), DishId: r.GetGuid(1), IsLeftover: r.GetBoolean(2)),
            parameters).ToLookup(md => md.MealId);

        var mealType = References.Resolver(mealTypes);
        var dish = References.Resolver(dishes);
        return plans
            .Select(p => new Plan(
                p.Id,
                p.Date,
                meals[p.Id]
                    .Select(m => new Meal(
                        m.Id,
                        mealType(m.TypeId),
                        mealDishes[m.Id].Select(md => new MealDish(dish(md.DishId), md.IsLeftover)).ToList()))
                    .ToList()))
            .ToList();
    }
}
