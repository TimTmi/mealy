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
    public IReadOnlyList<Plan> GetAll() => Load("TRUE");

    public Plan? GetById(Guid id) => Load("p.id = $id", ("$id", id)).SingleOrDefault();

    /// <summary>The plans from <paramref name="from"/> to <paramref name="to"/>, both included, by date.</summary>
    public IReadOnlyList<Plan> GetBetween(DateOnly from, DateOnly to) =>
        Load("p.date BETWEEN $from AND $to", ("$from", from), ("$to", to));

    /// <summary>The last day with a plan; null when nothing is planned.</summary>
    public DateOnly? LastDate() =>
        db.Query("SELECT date FROM plan ORDER BY date DESC LIMIT 1", r => r.GetFieldValue<DateOnly>(0))
            .Select(date => (DateOnly?)date).SingleOrDefault();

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

    // The filter is a condition on the plan, as p.
    private List<Plan> Load(string filter, params (string, object?)[] parameters)
    {
        var plans = db.Query(
            $"SELECT p.id, p.date FROM plan p WHERE {filter} ORDER BY p.date",
            r => (Id: r.GetGuid(0), Date: r.GetFieldValue<DateOnly>(1)),
            parameters);
        var meals = db.Query(
            $"""
            SELECT m.id, m.plan_id, m.meal_type_id FROM meal m JOIN plan p ON p.id = m.plan_id
            WHERE {filter} ORDER BY m.plan_id, m.position
            """,
            r => (Id: r.GetGuid(0), PlanId: r.GetGuid(1), TypeId: r.GetGuid(2)),
            parameters).ToLookup(m => m.PlanId);
        var mealDishes = db.Query(
            $"""
            SELECT md.meal_id, md.dish_id, md.is_leftover FROM meal_dish md
            JOIN meal m ON m.id = md.meal_id JOIN plan p ON p.id = m.plan_id
            WHERE {filter} ORDER BY md.meal_id, md.position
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
