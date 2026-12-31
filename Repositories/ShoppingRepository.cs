using System;
using System.Collections.Generic;
using System.Linq;
using mealy.Ingredients;
using mealy.Shopping;

namespace mealy.Repositories;

/// <summary>
/// The shopping list: derived from the plans, except for what was bought, which is stored per planned day so that
/// overlapping ranges agree on it (D20).
/// </summary>
public sealed class ShoppingRepository(Database db, PlanRepository plans)
{
    /// <summary>
    /// What the plans in the range need, by category then ingredient name. Every occurrence of a dish counts, except
    /// leftovers (D10). What was bought counts for the range as a whole, so moving a dish within it changes nothing.
    /// </summary>
    public IReadOnlyList<ShoppingItem> GetItems(DateRange range)
    {
        var bought = db.Query(
            "SELECT ingredient_id, amount FROM shopping_bought WHERE date BETWEEN $from AND $to",
            r => (Ingredient: r.GetGuid(0), Amount: r.GetDecimal(1)),
            ("$from", range.From), ("$to", range.To)).ToLookup(b => b.Ingredient, b => b.Amount);

        return Needs(range)
            .GroupBy(n => n.Ingredient.Id)
            .Select(g => new ShoppingItem(g.First().Ingredient, g.Sum(n => n.Amount), bought[g.Key].Sum()))
            .OrderBy(i => i.Ingredient.Category.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(i => i.Ingredient.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    /// <summary>Marks all the range needs of an ingredient as bought, or none of it.</summary>
    public void SetBought(DateRange range, Guid ingredientId, bool isBought)
    {
        var days = isBought
            ? Needs(range).Where(n => n.Ingredient.Id == ingredientId).GroupBy(n => n.Date, n => n.Amount).ToList()
            : [];

        using var transaction = db.Connection.BeginTransaction();
        db.Execute(
            "DELETE FROM shopping_bought WHERE ingredient_id = $ingredient AND date BETWEEN $from AND $to",
            ("$ingredient", ingredientId), ("$from", range.From), ("$to", range.To));
        foreach (var day in days)
        {
            db.Execute(
                "INSERT INTO shopping_bought (date, ingredient_id, amount) VALUES ($date, $ingredient, $amount)",
                ("$date", day.Key), ("$ingredient", ingredientId), ("$amount", day.Sum()));
        }

        transaction.Commit();
    }

    private IEnumerable<(DateOnly Date, Ingredient Ingredient, decimal Amount)> Needs(DateRange range) =>
        from plan in plans.GetBetween(range.From, range.To)
        from meal in plan.Meals
        from dish in meal.Dishes
        where !dish.IsLeftover
        from item in dish.Dish.Ingredients
        select (plan.Date, item.Ingredient, item.Amount);
}
