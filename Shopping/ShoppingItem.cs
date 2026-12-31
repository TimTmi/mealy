using System;
using mealy.Ingredients;

namespace mealy.Shopping;

/// <summary>
/// An ingredient on the shopping list: what the plan needs for the list's dates, what the user made of that, and how
/// much was already bought (D21).
/// </summary>
public class ShoppingItem(Ingredient ingredient, decimal planned, decimal bought = 0, ShoppingEdit? edit = null)
{
    public Ingredient Ingredient { get; } = ingredient;

    /// <summary>What the plan needs now; 0 when only the user wants it.</summary>
    public decimal Planned { get; } = planned;

    public decimal Bought { get; } = bought;
    public ShoppingEdit? Edit { get; } = edit;

    /// <summary>The amount to buy: the user's if they set one, else the plan's.</summary>
    public decimal Needed => Edit?.Amount ?? Planned;

    public decimal Remaining => Math.Max(0, Needed - Bought);
    public bool IsBought => Remaining == 0;
    public bool IsRemoved => Edit?.IsRemoved ?? false;
}
