using System;

namespace mealy.Shopping;

/// <summary>Something the user added to the shopping list as text, e.g. "soap" (D21).</summary>
public class ShoppingExtra(Guid id, string name, bool isBought, bool isRemoved) : IEntity
{
    public Guid Id { get; } = id;
    public string Name { get; } = name;
    public bool IsBought { get; } = isBought;

    /// <summary>Taken off the list; it still shows, crossed out.</summary>
    public bool IsRemoved { get; } = isRemoved;
}
