using Microsoft.Data.Sqlite;

namespace mealy.Repositories;

internal static class SqliteErrors
{
    private const int ConstraintForeignKey = 787;
    private const int ConstraintUnique = 2067;

    public static bool IsForeignKey(SqliteException e) => e.SqliteExtendedErrorCode == ConstraintForeignKey;

    public static bool IsUnique(SqliteException e) => e.SqliteExtendedErrorCode == ConstraintUnique;
}
