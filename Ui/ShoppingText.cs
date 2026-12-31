using System.Linq;
using mealy.Ingredients;
using mealy.Shopping;

namespace mealy.Ui;

/// <summary>How the shopping list reads: amounts and notes on its tiles, and the list as plain text to paste elsewhere.</summary>
public static class ShoppingText
{
    /// <summary>The heading of the items that are not ingredients.</summary>
    public const string Extras = "Other";

    /// <summary>
    /// What is still to buy, a block per category: its name, then "- Rice: 200 g" lines; the extras come last.
    /// Empty when nothing is left.
    /// </summary>
    public static string Format(ShoppingList list)
    {
        var blocks = list.Items
            .Where(i => !i.IsBought && !i.IsRemoved)
            .GroupBy(i => i.Ingredient.Category.Id)
            .Select(g => g
                .Select(i => $"- {i.Ingredient.Name}: {Amount(i.Remaining, i.Ingredient)}")
                .Prepend(g.First().Ingredient.Category.Name));
        var extras = list.Extras.Where(e => !e.IsBought && !e.IsRemoved).Select(e => $"- {e.Name}").ToList();
        if (extras.Count > 0)
            blocks = blocks.Append(extras.Prepend(Extras));
        return string.Join("\n\n", blocks.Select(lines => string.Join("\n", lines)));
    }

    /// <summary>"200 g".</summary>
    public static string Amount(decimal amount, Ingredient ingredient) =>
        $"{AmountText.Format(amount)} {ingredient.Unit.Name}";

    /// <summary>
    /// The original value behind an edit: "plan: 200 g", or "plan: 250 g, was 200 g" once the plan has changed since;
    /// "added" when the plan never needed it. Empty when there is nothing to add to the amount shown.
    /// </summary>
    public static string PlanNote(ShoppingItem item)
    {
        if (item.Edit is not { } edit)
            return "";
        string Plan(decimal amount) => amount == 0 ? "none" : Amount(amount, item.Ingredient);
        if (edit.Planned != item.Planned)
            return $"plan: {Plan(item.Planned)}, was {Plan(edit.Planned)}";
        if (item.Planned == 0)
            return "added";
        return edit.Amount == null ? "" : $"plan: {Plan(item.Planned)}";
    }
}
