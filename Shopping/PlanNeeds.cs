using System;
using System.Collections.Generic;
using System.Linq;
using mealy.Ingredients;
using mealy.Plans;

namespace mealy.Shopping;

public static class PlanNeeds
{
    /// <summary>
    /// How much of each ingredient the plans need, by its id. Every occurrence of a dish counts, except leftovers (D10).
    /// </summary>
    public static Dictionary<Guid, (Ingredient Ingredient, decimal Amount)> Of(IEnumerable<Plan> plans) =>
        (from plan in plans
         from meal in plan.Meals
         from dish in meal.Dishes
         where !dish.IsLeftover
         from need in dish.Dish.Ingredients
         group need by need.Ingredient.Id)
        .ToDictionary(g => g.Key, g => (g.First().Ingredient, g.Sum(n => n.Amount)));
}
