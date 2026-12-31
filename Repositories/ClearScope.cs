namespace mealy.Repositories;

/// <summary>What to clear (D23). Each one includes those before it, which depend on it.</summary>
public enum ClearScope
{
    Shopping,
    Plan,
    Dishes,
    Ingredients,

    /// <summary>Also units, categories and meal types, whose defaults come back.</summary>
    All,
}
