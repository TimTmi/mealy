using System;

namespace mealy.Repositories;

/// <summary>Clears the user's data (D23), copies it as text and replaces it with such a copy (D24).</summary>
public sealed class DataCleaner(Database db)
{
    /// <summary>
    /// Clears <paramref name="scope"/> and what depends on it; the settings stay. If anything fails, nothing is cleared.
    /// </summary>
    public void Clear(ClearScope scope)
    {
        // Rows in use can't be deleted, so what depends on others goes first. Owned rows cascade.
        using var transaction = db.Connection.BeginTransaction();
        db.Execute("DELETE FROM shopping_list; DELETE FROM shopping_item; DELETE FROM shopping_extra");
        if (scope >= ClearScope.Plan)
            db.Execute("DELETE FROM plan");
        if (scope >= ClearScope.Dishes)
            db.Execute("DELETE FROM dish");
        if (scope >= ClearScope.Ingredients)
            db.Execute("DELETE FROM ingredient");
        if (scope >= ClearScope.All)
        {
            db.Execute(
                "DELETE FROM unit; DELETE FROM ingredient_category; DELETE FROM dish_category; DELETE FROM meal_type");
            db.SeedLookups();
        }

        transaction.Commit();
    }

    /// <summary>Everything as text, for <see cref="Replace"/> on another device.</summary>
    public string CopyAsText() => DatabaseText.Write(db);

    /// <summary>
    /// Replaces everything, settings included, with a text from <see cref="CopyAsText"/>. If anything
    /// fails, nothing is replaced.
    /// </summary>
    /// <exception cref="FormatException">The text is not a usable copy.</exception>
    public void Replace(string text)
    {
        using var copy = DatabaseText.Parse(text);
        DatabaseText.Load(db, copy);
    }
}
