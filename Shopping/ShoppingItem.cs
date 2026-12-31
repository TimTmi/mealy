using System;
using mealy.Ingredients;

namespace mealy.Shopping;

/// <summary>An ingredient the planned days need, and how much of it was already bought for them (D20).</summary>
public class ShoppingItem(
    Ingredient ingredient, decimal needed, decimal bought)
{
    public Ingredient Ingredient { get; } = ingredient;
    public decimal Needed { get; } = needed;
    public decimal Bought { get; } = bought;
    public decimal Remaining => Math.Max(0, Needed - Bought);
    public bool IsBought => Remaining == 0;
}
