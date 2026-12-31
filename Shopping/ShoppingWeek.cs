using System;
using System.Collections.Generic;
using System.Linq;
using mealy.Dishes;
using mealy.Plans;

namespace mealy.Shopping;

/// <summary>Up to 7 days of the shopping list (D22): their plan, and the part of what is still to buy that is theirs.</summary>
public class ShoppingWeek(
    DateRange dates, IReadOnlyList<Plan> plans, IReadOnlyList<IngredientAmount> items,
    IReadOnlyList<ShoppingExtra> extras)
{
    private const int Days = 7;

    public DateRange Dates { get; } = dates;

    /// <summary>By date; days without a plan have none.</summary>
    public IReadOnlyList<Plan> Plans { get; } = plans;

    /// <summary>What is still to buy, in the list's order.</summary>
    public IReadOnlyList<IngredientAmount> Items { get; } = items;

    /// <summary>Those still to buy.</summary>
    public IReadOnlyList<ShoppingExtra> Extras { get; } = extras;

    public bool IsEmpty =>
        Items.Count == 0 && Extras.Count == 0 && Plans.All(p => p.Meals.All(m => m.Dishes.Count == 0));

    /// <summary>
    /// Splits the list into weeks counted from its first day; the last one may be shorter. Together they need exactly
    /// what the list still does. What has no day of its own is spread: extras and a raised amount go to the first
    /// week, a lowered amount comes off the last weeks, and what was bought covers the first weeks.
    /// </summary>
    /// <param name="plans">The plans for the list's dates.</param>
    public static IReadOnlyList<ShoppingWeek> Split(ShoppingList list, IReadOnlyList<Plan> plans)
    {
        var weeks = new List<(DateRange Dates, List<Plan> Plans, List<IngredientAmount> Items)>();
        for (var from = list.Dates.From; from <= list.Dates.To; from = from.AddDays(Days))
        {
            var last = from.AddDays(Days - 1);
            var dates = new DateRange(from, last < list.Dates.To ? last : list.Dates.To);
            weeks.Add((dates, plans.Where(p => p.Date >= dates.From && p.Date <= dates.To).ToList(), []));
        }

        var needs = weeks.Select(w => PlanNeeds.Of(w.Plans)).ToList();
        foreach (var item in list.Items.Where(i => !i.IsRemoved && !i.IsBought))
        {
            var id = item.Ingredient.Id;
            var amounts = needs.Select(n => n.TryGetValue(id, out var need) ? need.Amount : 0).ToArray();
            var raised = item.Needed - amounts.Sum();
            if (raised > 0)
                amounts[0] += raised;
            else
                TakeOff(amounts, -raised, Enumerable.Range(0, amounts.Length).Reverse());
            TakeOff(amounts, item.Bought, Enumerable.Range(0, amounts.Length));

            for (var i = 0; i < amounts.Length; i++)
                if (amounts[i] > 0)
                    weeks[i].Items.Add(new IngredientAmount(item.Ingredient, amounts[i]));
        }

        var extras = list.Extras.Where(e => !e.IsBought && !e.IsRemoved).ToList();
        return weeks.Select((w, i) => new ShoppingWeek(w.Dates, w.Plans, w.Items, i == 0 ? extras : [])).ToList();
    }

    // Takes a total off the amounts, emptying each before going on to the next.
    private static void TakeOff(decimal[] amounts, decimal total, IEnumerable<int> order)
    {
        foreach (var i in order)
        {
            var taken = Math.Min(amounts[i], total);
            amounts[i] -= taken;
            total -= taken;
        }
    }
}
