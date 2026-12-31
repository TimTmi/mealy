using System.Collections.Generic;
using System.Linq;
using mealy.Ingredients;
using mealy.Shopping;

namespace mealy.Ui;

/// <summary>The shopping list as plain text, to paste into a message or a notes app.</summary>
public static class ShoppingText
{
    /// <summary>What is still to buy, a block per category: its name, then "- Rice: 200 g" lines.</summary>
    public static string Format(IEnumerable<ShoppingItem> items) => string.Join("\n\n", items
        .Where(i => !i.IsBought)
        .GroupBy(i => i.Ingredient.Category.Id)
        .Select(g => string.Join("\n", g
            .Select(i => $"- {i.Ingredient.Name}: {Amount(i.Remaining, i.Ingredient)}")
            .Prepend(g.First().Ingredient.Category.Name))));

    /// <summary>"200 g".</summary>
    public static string Amount(decimal amount, Ingredient ingredient) =>
        $"{AmountText.Format(amount)} {ingredient.Unit.Name}";
}
