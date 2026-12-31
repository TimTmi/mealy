using System;
using System.Globalization;
using System.IO;

namespace mealy.Repositories;

/// <summary>
/// Clears the user's data (D23), never without a backup of the whole database made first. Backups are kept: nothing
/// deletes or overwrites them.
/// </summary>
/// <param name="backupFolder">Where backups go; created when first needed.</param>
public sealed class DataCleaner(Database db, string backupFolder)
{
    public string BackupFolder => backupFolder;

    /// <summary>
    /// Backs up, then clears <paramref name="scope"/> and what depends on it; the settings stay. If anything fails,
    /// nothing is cleared.
    /// </summary>
    /// <returns>The backup's path.</returns>
    /// <exception cref="BackupFailedException">There is no backup, so nothing was cleared.</exception>
    public string Clear(ClearScope scope)
    {
        var backup = BackUp();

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
        return backup;
    }

    // Written under another name first, so a file named like a backup is always a complete one.
    private string BackUp()
    {
        var partial = "";
        try
        {
            Directory.CreateDirectory(backupFolder);
            var path = FreePath();
            partial = path + ".partial";
            db.BackUpTo(partial);
            File.Move(partial, path);
            return path;
        }
        catch (Exception e)
        {
            DeletePartial(partial);
            throw new BackupFailedException(e);
        }
    }

    private string FreePath()
    {
        var name = $"mealy-{DateTime.Now.ToString("yyyy-MM-dd-HHmmss", CultureInfo.InvariantCulture)}";
        var path = Path.Combine(backupFolder, $"{name}.db");
        for (var n = 2; File.Exists(path); n++)
            path = Path.Combine(backupFolder, $"{name}-{n}.db");
        return path;
    }

    // Best effort: what matters to the user is why the backup failed.
    private static void DeletePartial(string path)
    {
        try
        {
            if (path.Length > 0)
                File.Delete(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
