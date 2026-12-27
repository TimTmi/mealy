using System;
using System.Collections.Generic;
using System.Globalization;
using Microsoft.Data.Sqlite;

namespace mealy.Repositories;

/// <summary>
/// Owns the app's single SQLite connection and brings its schema up to <see cref="SchemaVersion"/>.
/// Tables are STRICT. Guids are stored as lowercase TEXT (the library would bind a raw Guid as uppercase
/// TEXT, which the id CHECK rejects), decimals as invariant TEXT, dates as TEXT yyyy-MM-dd; repositories
/// bind through <see cref="Execute"/> / <see cref="Query{T}"/>, which apply these formats.
/// </summary>
public sealed class Database : IDisposable
{
    public const int SchemaVersion = 3;

    public SqliteConnection Connection { get; }

    /// <param name="dataSource">File path, or ":memory:" for a private in-memory database.</param>
    public Database(string dataSource)
    {
        var connectionString = new SqliteConnectionStringBuilder { DataSource = dataSource }.ToString();
        Connection = new SqliteConnection(connectionString);
        Connection.Open();
        try
        {
            // Must run outside a transaction; it is per-connection, so it lives as long as Connection.
            Execute("PRAGMA foreign_keys = ON;");
            Migrate();
        }
        catch
        {
            Connection.Dispose();
            throw;
        }
    }

    public void Dispose() => Connection.Dispose();

    private void Migrate()
    {
        using var transaction = Connection.BeginTransaction();

        var version = Convert.ToInt32(Scalar("PRAGMA user_version;"));
        if (version > SchemaVersion)
        {
            throw new InvalidOperationException(
                $"Database schema version {version} is newer than this app supports ({SchemaVersion}).");
        }

        if (version < 1)
        {
            Execute(SchemaV1);
            Execute(SeedV1);
        }

        if (version < 2)
        {
            Execute(SchemaV2);
        }

        if (version < 3)
        {
            RenameDuplicateIngredientsV3();
            Execute(SchemaV3);
        }

        if (version < SchemaVersion)
        {
            Execute($"PRAGMA user_version = {SchemaVersion};");
        }

        transaction.Commit();
    }

    /// <summary>Runs a statement. Parameter values go through <see cref="ToDbValue"/>.</summary>
    internal void Execute(string sql, params (string Name, object Value)[] parameters)
    {
        using var command = Command(sql, parameters);
        command.ExecuteNonQuery();
    }

    /// <summary>Runs a query and maps every row; the reader is closed before returning.</summary>
    internal List<T> Query<T>(
        string sql, Func<SqliteDataReader, T> map, params (string Name, object Value)[] parameters)
    {
        using var command = Command(sql, parameters);
        using var reader = command.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read())
        {
            rows.Add(map(reader));
        }

        return rows;
    }

    private object? Scalar(string sql)
    {
        using var command = Command(sql, []);
        return command.ExecuteScalar();
    }

    private SqliteCommand Command(string sql, (string Name, object Value)[] parameters)
    {
        var command = Connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, ToDbValue(value));
        }

        return command;
    }

    // The single place domain values become column values, so storage formats can't drift per query.
    private static object ToDbValue(object value) => value switch
    {
        Guid guid => guid.ToString(),
        DateOnly date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        decimal number => number.ToString(CultureInfo.InvariantCulture),
        _ => value,
    };

    // References to other entities use the default ON DELETE NO ACTION: with immediate constraints it blocks
    // deleting a referenced row just like RESTRICT, but reports SQLITE_CONSTRAINT_FOREIGNKEY, which
    // repositories translate to EntityInUseException (RESTRICT reports a generic trigger constraint).
    private const string SchemaV1 = """
        CREATE TABLE unit (
            id   TEXT NOT NULL PRIMARY KEY CHECK (id = lower(id) AND length(id) = 36),
            name TEXT NOT NULL COLLATE NOCASE UNIQUE
        ) STRICT;

        CREATE TABLE ingredient_category (
            id   TEXT NOT NULL PRIMARY KEY CHECK (id = lower(id) AND length(id) = 36),
            name TEXT NOT NULL COLLATE NOCASE UNIQUE
        ) STRICT;

        CREATE TABLE dish_category (
            id   TEXT NOT NULL PRIMARY KEY CHECK (id = lower(id) AND length(id) = 36),
            name TEXT NOT NULL COLLATE NOCASE UNIQUE
        ) STRICT;

        CREATE TABLE meal_type (
            id   TEXT NOT NULL PRIMARY KEY CHECK (id = lower(id) AND length(id) = 36),
            name TEXT NOT NULL COLLATE NOCASE UNIQUE
        ) STRICT;

        CREATE TABLE ingredient (
            id          TEXT NOT NULL PRIMARY KEY CHECK (id = lower(id) AND length(id) = 36),
            name        TEXT NOT NULL,
            unit_id     TEXT NOT NULL REFERENCES unit (id),
            category_id TEXT NOT NULL REFERENCES ingredient_category (id)
        ) STRICT;
        CREATE INDEX ix_ingredient_unit_id ON ingredient (unit_id);
        CREATE INDEX ix_ingredient_category_id ON ingredient (category_id);

        CREATE TABLE dish (
            id          TEXT NOT NULL PRIMARY KEY CHECK (id = lower(id) AND length(id) = 36),
            name        TEXT NOT NULL,
            category_id TEXT NOT NULL REFERENCES dish_category (id)
        ) STRICT;
        CREATE INDEX ix_dish_category_id ON dish (category_id);

        CREATE TABLE dish_ingredient (
            dish_id       TEXT    NOT NULL REFERENCES dish (id) ON DELETE CASCADE,
            position      INTEGER NOT NULL,
            ingredient_id TEXT    NOT NULL REFERENCES ingredient (id),
            amount        TEXT    NOT NULL,
            PRIMARY KEY (dish_id, position)
        ) STRICT;
        CREATE INDEX ix_dish_ingredient_ingredient_id ON dish_ingredient (ingredient_id);

        CREATE TABLE plan (
            id   TEXT NOT NULL PRIMARY KEY CHECK (id = lower(id) AND length(id) = 36),
            date TEXT NOT NULL UNIQUE CHECK (date IS strftime('%Y-%m-%d', date))
        ) STRICT;

        CREATE TABLE meal (
            id           TEXT    NOT NULL PRIMARY KEY CHECK (id = lower(id) AND length(id) = 36),
            plan_id      TEXT    NOT NULL REFERENCES plan (id) ON DELETE CASCADE,
            position     INTEGER NOT NULL,
            meal_type_id TEXT    NOT NULL REFERENCES meal_type (id),
            UNIQUE (plan_id, position)
        ) STRICT;
        CREATE INDEX ix_meal_meal_type_id ON meal (meal_type_id);

        CREATE TABLE meal_dish (
            meal_id  TEXT    NOT NULL REFERENCES meal (id) ON DELETE CASCADE,
            position INTEGER NOT NULL,
            dish_id  TEXT    NOT NULL REFERENCES dish (id),
            PRIMARY KEY (meal_id, position)
        ) STRICT;
        CREATE INDEX ix_meal_dish_dish_id ON meal_dish (dish_id);
        """;

    // Leftovers are eaten but not cooked again, so the shopping list skips them.
    private const string SchemaV2 = """
        ALTER TABLE meal_dish ADD COLUMN is_leftover INTEGER NOT NULL DEFAULT 0 CHECK (is_leftover IN (0, 1));
        """;

    // Ingredient names become unique, ignoring case, like lookup names.
    private const string SchemaV3 = """
        CREATE UNIQUE INDEX ux_ingredient_name ON ingredient (name COLLATE NOCASE);
        """;

    // Frozen v3 step, run before SchemaV3: names that clash ignoring case keep the first-added row's name;
    // later ones get the first free "name (n)", so no row is lost. The free check folds case at least as
    // widely as NOCASE (ASCII only), so a new name never clashes under the index.
    private void RenameDuplicateIngredientsV3()
    {
        var taken = new HashSet<string>(
            Query("SELECT name FROM ingredient", r => r.GetString(0)), StringComparer.OrdinalIgnoreCase);
        var duplicates = Query(
            """
            SELECT id, name FROM (
                SELECT id, name, row_number() OVER (PARTITION BY name COLLATE NOCASE ORDER BY rowid) AS n
                FROM ingredient)
            WHERE n > 1 ORDER BY name COLLATE NOCASE, n
            """,
            r => (Id: r.GetString(0), Name: r.GetString(1)));

        foreach (var (id, name) in duplicates)
        {
            var suffix = 2;
            while (taken.Contains($"{name} ({suffix})"))
                suffix++;
            var renamed = $"{name} ({suffix})";
            taken.Add(renamed);
            Execute("UPDATE ingredient SET name = $name WHERE id = $id", ("$name", renamed), ("$id", id));
        }
    }

    // Fixed ids (lowercase Guid "D" format, matching Guid.ToString()) so defaults are stable across installs.
    private const string SeedV1 = """
        INSERT INTO unit (id, name) VALUES
            ('ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', 'g'),
            ('2ae91ac2-8b33-492c-8b4f-629976bc1c51', 'kg'),
            ('ddc2430f-2559-496c-8fe0-43f1abff6887', 'ml'),
            ('1164026e-bc02-4845-8774-b47167b45658', 'l'),
            ('297e4751-47e8-4f6f-86d6-b79f27f38676', 'pcs'),
            ('fc41ed19-325b-47e7-b177-461e83dc7383', 'tbsp'),
            ('4374b9c0-f1df-44e3-8557-54f4a485131e', 'tsp');

        INSERT INTO ingredient_category (id, name) VALUES
            ('b9b283b7-6eea-4bc4-bf61-bd722cc41a74', 'Produce'),
            ('1a522775-4742-4d73-b087-a4fb5a8605dc', 'Meat & Fish'),
            ('35fa4040-a223-4f2f-bd23-8dbc4e94f4d6', 'Dairy & Eggs'),
            ('c1359684-1f13-43a9-99b2-072c71642755', 'Grains & Bakery'),
            ('5f25ed3b-c8c0-4dbb-b57b-e70a35ff8011', 'Pantry'),
            ('2b58386a-1d78-4c84-b0ea-a850642a5727', 'Spices & Condiments'),
            ('769871da-a090-45c0-ab8a-ce9b2efbbe95', 'Frozen');

        INSERT INTO dish_category (id, name) VALUES
            ('69fea21d-7a2e-472c-8b36-f92c3e0633e5', 'Main'),
            ('03e2b882-3acb-455c-9bbb-379ded15ce90', 'Side'),
            ('8083b31c-8606-48f2-80b3-d5ae5e3c4603', 'Soup'),
            ('e9b1f991-f591-4908-906f-4bb08c5eb562', 'Salad'),
            ('e1ac35da-2bf4-491c-af71-dbc1268bc646', 'Dessert'),
            ('7b52d073-baf5-4a54-a530-c1172d46e3bb', 'Drink');

        INSERT INTO meal_type (id, name) VALUES
            ('641bdf6d-06cf-49a9-8f21-a39b03fe860b', 'Breakfast'),
            ('ab324611-f457-4079-af11-bc12b248625a', 'Lunch'),
            ('dc04bd9f-f805-48b0-bcf8-c478bf9478c7', 'Dinner'),
            ('f79f29a5-4f1c-4df4-9b11-6c8dfd8e3b3c', 'Snack');
        """;
}
