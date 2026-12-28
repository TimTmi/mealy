namespace mealy;

/// <summary>
/// A lookup drawn with an optional colour and icon (D14): categories and meal types, not units. Both are keys,
/// a palette entry and an icon name; null, or a key the app no longer knows, means none.
/// </summary>
public interface IStyledLookup : IEntity
{
    string Name { get; }
    string? Color { get; }
    string? Icon { get; }
}
