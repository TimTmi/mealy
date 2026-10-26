namespace mealy.Inventory;

public class InventoryTransactionType(
    string id, string name)
{
    public string Id { get; } = id;
    public string Name { get; } = name;
}