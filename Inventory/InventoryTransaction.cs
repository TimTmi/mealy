using System;

namespace mealy.Inventory;

public class InventoryTransaction(
    string id, InventoryEntry entry, decimal changeAmount, InventoryTransactionType type, DateTime timestamp)
{
    public string Id { get; } = id;
    public InventoryEntry  Entry { get; } = entry;
    public decimal ChangeAmount { get; } = changeAmount;
    public InventoryTransactionType Type { get; } = type;
    public DateTime Timestamp { get; } = timestamp;
}