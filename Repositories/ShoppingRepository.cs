using System;
using System.Collections.Generic;
using System.Linq;
using mealy.Ingredients;
using mealy.Shopping;

namespace mealy.Repositories;

/// <summary>
/// The one current shopping list (D21). It stores its dates, what was bought, the user's edits and extra items; what
/// the plan needs is derived on every read, so the list follows the plan.
/// </summary>
public sealed class ShoppingRepository(Database db, PlanRepository plans, IRepository<Ingredient> ingredients)
{
    /// <summary>The current list, or null before the first one.</summary>
    public ShoppingList? Get()
    {
        if (FindDates() is not { } dates)
            return null;

        var items = LoadItems(dates);
        var extras = db.Query(
            "SELECT id, name, is_bought, is_removed FROM shopping_extra ORDER BY position",
            r => new ShoppingExtra(r.GetGuid(0), r.GetString(1), r.GetBoolean(2), r.GetBoolean(3)));
        return new ShoppingList(
            dates,
            // Bought or removed for days that are no longer on the list: kept, but there is nothing to show.
            items.Where(i => i.Needed > 0).ToList(),
            extras,
            extras.Count > 0 || items.Any(i => i.Bought > 0 || i.Edit != null));
    }

    /// <summary>Replaces the current list, if any, with a clean one.</summary>
    public void Start(DateRange dates)
    {
        using var transaction = db.Connection.BeginTransaction();
        db.Execute("DELETE FROM shopping_list; DELETE FROM shopping_item; DELETE FROM shopping_extra");
        db.Execute(
            "INSERT INTO shopping_list (id, from_date, to_date) VALUES (1, $from, $to)",
            ("$from", dates.From), ("$to", dates.To));
        transaction.Commit();
    }

    /// <summary>Moves the list to other days, keeping what was bought, the edits and the extras.</summary>
    public void SetDates(DateRange dates) => db.Execute(
        "UPDATE shopping_list SET from_date = $from, to_date = $to", ("$from", dates.From), ("$to", dates.To));

    /// <summary>Marks all that is needed of an ingredient as bought, or none of it.</summary>
    public void SetBought(Guid ingredientId, bool isBought)
    {
        var item = LoadItem(ingredientId);
        Save(item, isBought ? item.Needed : 0, item.Edit);
    }

    /// <summary>Sets how much of an ingredient to buy. The plan's own amount undoes the edit.</summary>
    public void SetAmount(Guid ingredientId, decimal amount)
    {
        var item = LoadItem(ingredientId);
        Save(item, item.Bought, EditTo(item, amount));
    }

    /// <summary>
    /// Adds to what is needed of an ingredient, which puts it on the list if it isn't. One that was removed or not
    /// on the list starts from nothing, needed or bought.
    /// </summary>
    public void AddAmount(Guid ingredientId, decimal amount)
    {
        var item = LoadItem(ingredientId);
        var isOnList = item.Needed > 0 && !item.IsRemoved;
        Save(item, isOnList ? item.Bought : 0, EditTo(item, isOnList ? item.Needed + amount : amount));
    }

    /// <summary>Takes an ingredient off the list, or puts it back as it was.</summary>
    public void SetRemoved(Guid ingredientId, bool isRemoved)
    {
        var item = LoadItem(ingredientId);
        var amount = item.Edit?.Amount;
        Save(item, item.Bought, isRemoved ? new ShoppingEdit(amount, true, item.Planned)
            : amount == null ? null
            : item.Edit! with { IsRemoved = false });
    }

    /// <summary>Adds an item as text. One of the same name, ignoring case, is put back on the list instead.</summary>
    public void AddExtra(string name) => db.Execute(
        """
        INSERT INTO shopping_extra (id, position, name)
        VALUES ($id, (SELECT coalesce(max(position), -1) + 1 FROM shopping_extra), $name)
        ON CONFLICT (name) DO UPDATE SET is_bought = 0, is_removed = 0
        """,
        ("$id", Guid.NewGuid()), ("$name", name));

    public void SetExtraBought(Guid id, bool isBought) => db.Execute(
        "UPDATE shopping_extra SET is_bought = $bought WHERE id = $id", ("$bought", isBought), ("$id", id));

    public void SetExtraRemoved(Guid id, bool isRemoved) => db.Execute(
        "UPDATE shopping_extra SET is_removed = $removed WHERE id = $id", ("$removed", isRemoved), ("$id", id));

    private static ShoppingEdit? EditTo(ShoppingItem item, decimal amount) =>
        amount == item.Planned ? null : new ShoppingEdit(amount, false, item.Planned);

    private DateRange? FindDates() => db.Query(
        "SELECT from_date, to_date FROM shopping_list",
        r => (DateRange?)new DateRange(r.GetFieldValue<DateOnly>(0), r.GetFieldValue<DateOnly>(1))).SingleOrDefault();

    private ShoppingItem LoadItem(Guid ingredientId)
    {
        var dates = FindDates() ?? throw new InvalidOperationException("There is no shopping list.");
        return LoadItems(dates).FirstOrDefault(i => i.Ingredient.Id == ingredientId)
            ?? new ShoppingItem(References.Resolver(ingredients)(ingredientId), 0);
    }

    // What the plan needs for the dates, joined with every stored row, by category then ingredient name. Every
    // occurrence of a dish counts, except leftovers (D10).
    private List<ShoppingItem> LoadItems(DateRange dates)
    {
        var needs =
            from plan in plans.GetBetween(dates.From, dates.To)
            from meal in plan.Meals
            from dish in meal.Dishes
            where !dish.IsLeftover
            from need in dish.Dish.Ingredients
            group need by need.Ingredient.Id;
        var planned = needs.ToDictionary(g => g.Key, g => (g.First().Ingredient, Amount: g.Sum(n => n.Amount)));

        var stored = db.Query(
            "SELECT ingredient_id, bought, amount, is_removed, planned FROM shopping_item",
            r => (
                Id: r.GetGuid(0),
                Bought: r.GetDecimal(1),
                Edit: r.IsDBNull(4) ? null
                    : new ShoppingEdit(r.IsDBNull(2) ? null : r.GetDecimal(2), r.GetBoolean(3), r.GetDecimal(4))))
            .ToDictionary(s => s.Id);

        var resolve = References.Resolver(ingredients);
        return planned.Keys.Union(stored.Keys)
            .Select(id =>
            {
                var need = planned.TryGetValue(id, out var p) ? p : (Ingredient: resolve(id), Amount: 0);
                var own = stored.GetValueOrDefault(id);
                return new ShoppingItem(need.Ingredient, need.Amount, own.Bought, own.Edit);
            })
            .OrderBy(i => i.Ingredient.Category.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(i => i.Ingredient.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private void Save(ShoppingItem item, decimal bought, ShoppingEdit? edit)
    {
        if (bought == 0 && edit == null)
        {
            db.Execute("DELETE FROM shopping_item WHERE ingredient_id = $id", ("$id", item.Ingredient.Id));
            return;
        }

        db.Execute(
            """
            INSERT INTO shopping_item (ingredient_id, bought, amount, is_removed, planned)
            VALUES ($id, $bought, $amount, $removed, $planned)
            ON CONFLICT (ingredient_id) DO UPDATE SET bought = excluded.bought, amount = excluded.amount,
                is_removed = excluded.is_removed, planned = excluded.planned
            """,
            ("$id", item.Ingredient.Id), ("$bought", bought), ("$amount", edit?.Amount),
            ("$removed", edit?.IsRemoved ?? false), ("$planned", edit?.Planned));
    }
}
