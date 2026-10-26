using System;
using mealy.Ingredients;

namespace mealy.Inventory;

public class InventoryEntry(
    string id, Ingredient ingredient, decimal amount, DateOnly? expirationDate)
{
    public string Id { get; } = id;
    public Ingredient Ingredient { get; } = ingredient;
    public decimal Amount { get; } = amount;
    public DateOnly? ExpirationDate { get; } = expirationDate;
}