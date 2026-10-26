using System;

namespace mealy.Inventory;

public class InventoryTransactionType(
    Guid id, string name)
{
    public Guid Id { get; } = id;
    public string Name { get; } = name;
}