using System;
using mealy.Ingredients;

namespace mealy.Inventory;

public class InventoryEntry(
    Guid id, Ingredient ingredient, decimal amount, DateOnly? expirationDate)
{
    public Guid Id { get; } = id;
    public Ingredient Ingredient { get; } = ingredient;
    public decimal Amount { get; } = amount;
    public DateOnly? ExpirationDate { get; } = expirationDate;
}