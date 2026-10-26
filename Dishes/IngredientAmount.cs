using mealy.Ingredients;

namespace mealy.Dishes;

public class IngredientAmount(
    Ingredient ingredient, decimal amount)
{
    public Ingredient Ingredient { get; } = ingredient;
    public decimal Amount { get; } = amount;
}