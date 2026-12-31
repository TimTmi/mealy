using System;
using System.Collections.Generic;
using System.Linq;
using mealy.Ingredients;

namespace mealy.Shopping;

/// <summary>Finds the ingredients meant by what is typed into the shopping list's add dropdown.</summary>
public static class IngredientSearch
{
    /// <summary>
    /// The ingredients whose name contains <paramref name="text"/>, best first: the name itself, then names starting
    /// with it, then the rest; by name within each. All of them, as they come, when nothing is typed.
    /// </summary>
    public static IReadOnlyList<Ingredient> Find(IReadOnlyList<Ingredient> ingredients, string text)
    {
        text = text.Trim();
        if (text.Length == 0)
            return ingredients;
        return ingredients
            .Where(i => i.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase))
            .OrderByDescending(i => IsNamed(i, text))
            .ThenByDescending(i => StartsWith(i, text))
            .ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    public static bool IsNamed(Ingredient ingredient, string text) =>
        ingredient.Name.Equals(text.Trim(), StringComparison.CurrentCultureIgnoreCase);

    public static bool StartsWith(Ingredient ingredient, string text) =>
        ingredient.Name.StartsWith(text.Trim(), StringComparison.CurrentCultureIgnoreCase);
}
