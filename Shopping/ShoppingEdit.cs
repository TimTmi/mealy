namespace mealy.Shopping;

/// <summary>What the user changed by hand about an ingredient on the shopping list (D21).</summary>
/// <param name="Amount">The amount to buy instead of the plan's; null when it was only removed.</param>
/// <param name="IsRemoved">Taken off the list; it still shows, crossed out.</param>
/// <param name="Planned">What the plan needed when the change was made; 0 for an added ingredient.</param>
public sealed record ShoppingEdit(decimal? Amount, bool IsRemoved, decimal Planned);
