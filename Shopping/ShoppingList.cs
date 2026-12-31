using System.Collections.Generic;

namespace mealy.Shopping;

/// <summary>The user's one shopping list, for the planned days in <see cref="Dates"/> (D21).</summary>
public class ShoppingList(
    DateRange dates, IReadOnlyList<ShoppingItem> items, IReadOnlyList<ShoppingExtra> extras, bool hasChanges)
{
    public DateRange Dates { get; } = dates;

    /// <summary>By category, then name.</summary>
    public IReadOnlyList<ShoppingItem> Items { get; } = items;

    /// <summary>In the order they were added.</summary>
    public IReadOnlyList<ShoppingExtra> Extras { get; } = extras;

    /// <summary>Whether a new list would lose anything: ticks, edits or extras, also those these dates don't show.</summary>
    public bool HasChanges { get; } = hasChanges;
}
