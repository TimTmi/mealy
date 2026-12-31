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
    public const int SchemaVersion = 12;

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

        if (version < 4)
        {
            Execute(SeedV4);
        }

        if (version < 5)
        {
            Execute(SchemaV5);
            Execute(SeedV5);
        }

        if (version < 6)
        {
            RenameDuplicateDishesV6();
            Execute(SchemaV6);
        }

        if (version < 7)
        {
            Execute(SeedV7);
        }

        if (version < 8)
        {
            Execute(SchemaV8);
        }

        if (version < 9)
        {
            Execute(SchemaV9);
        }

        if (version < 10)
        {
            Execute(SchemaV10);
        }

        if (version < 11)
        {
            Execute(SchemaV11);
        }

        if (version < 12)
        {
            Execute(SchemaV12);
        }

        if (version < SchemaVersion)
        {
            Execute($"PRAGMA user_version = {SchemaVersion};");
        }

        transaction.Commit();
    }

    /// <summary>
    /// Writes a consistent copy of the whole database to <paramref name="path"/>, replacing what is there. Can't run
    /// inside a transaction.
    /// </summary>
    internal void BackUpTo(string path)
    {
        // Not pooled, so the file is closed on return.
        var connectionString = new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString();
        using var copy = new SqliteConnection(connectionString);
        copy.Open();
        Connection.BackupDatabase(copy);
    }

    /// <summary>
    /// Puts the default units, categories and meal types into their emptied tables, as in a new database: the v1 rows
    /// with their v5 colours and icons and their v8 order.
    /// </summary>
    internal void SeedLookups() => Execute(SeedV1 + SeedV5 + OrderSeededMealTypes);

    /// <summary>Runs a statement. Parameter values go through <see cref="ToDbValue"/>.</summary>
    internal void Execute(string sql, params (string Name, object? Value)[] parameters)
    {
        using var command = Command(sql, parameters);
        command.ExecuteNonQuery();
    }

    /// <summary>Runs a query and maps every row; the reader is closed before returning.</summary>
    internal List<T> Query<T>(
        string sql, Func<SqliteDataReader, T> map, params (string Name, object? Value)[] parameters)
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

    private SqliteCommand Command(string sql, (string Name, object? Value)[] parameters)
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
    private static object ToDbValue(object? value) => value switch
    {
        null => DBNull.Value,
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

    // Categories and meal types get an optional colour and icon (D14). Both hold keys, not values: a palette
    // entry in Ui/Theme.tres and an SVG name under Icons/Lookups/; NULL or an unknown key shows none.
    private const string SchemaV5 = """
        ALTER TABLE ingredient_category ADD COLUMN color TEXT;
        ALTER TABLE ingredient_category ADD COLUMN icon TEXT;
        ALTER TABLE dish_category ADD COLUMN color TEXT;
        ALTER TABLE dish_category ADD COLUMN icon TEXT;
        ALTER TABLE meal_type ADD COLUMN color TEXT;
        ALTER TABLE meal_type ADD COLUMN icon TEXT;
        """;

    // Dish names become unique, ignoring case, like ingredient names (D16).
    private const string SchemaV6 = """
        CREATE UNIQUE INDEX ux_dish_name ON dish (name COLLATE NOCASE);
        """;

    // Meal types get an order, so a day lists its meals in eating order (D18): the seeded ones by fixed id
    // (Breakfast, Lunch, Dinner, Snack), then the user's by name. New ones go last (MealTypeRepository).
    private const string SchemaV8 = """
        ALTER TABLE meal_type ADD COLUMN position INTEGER NOT NULL DEFAULT 0;
        UPDATE meal_type SET position = o.position
        FROM (
            SELECT id, row_number() OVER (
                ORDER BY CASE id
                    WHEN '641bdf6d-06cf-49a9-8f21-a39b03fe860b' THEN 0
                    WHEN 'ab324611-f457-4079-af11-bc12b248625a' THEN 1
                    WHEN 'dc04bd9f-f805-48b0-bcf8-c478bf9478c7' THEN 2
                    WHEN 'f79f29a5-4f1c-4df4-9b11-6c8dfd8e3b3c' THEN 3
                    ELSE 4 END,
                name) - 1 AS position
            FROM meal_type) AS o
        WHERE o.id = meal_type.id;
        """;

    private const string SchemaV9 = """
        ALTER TABLE dish ADD COLUMN is_favorite INTEGER NOT NULL DEFAULT 0 CHECK (is_favorite IN (0, 1));
        """;

    // What was bought for a planned day (D20). Not tied to the plan row, which is replaced when a day is cleared.
    private const string SchemaV10 = """
        CREATE TABLE shopping_bought (
            date          TEXT NOT NULL CHECK (date IS strftime('%Y-%m-%d', date)),
            ingredient_id TEXT NOT NULL REFERENCES ingredient (id) ON DELETE CASCADE,
            amount        TEXT NOT NULL,
            PRIMARY KEY (date, ingredient_id)
        ) STRICT;
        CREATE INDEX ix_shopping_bought_ingredient_id ON shopping_bought (ingredient_id);
        """;

    // The shopping list becomes an entity (D21): one at most, with its own dates. What the plan needs is not stored:
    // shopping_item holds what was bought and changed by hand, planned being the plan's amount at that change.
    // Drops the ticks stored per day.
    private const string SchemaV11 = """
        DROP TABLE shopping_bought;

        CREATE TABLE shopping_list (
            id        INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
            from_date TEXT    NOT NULL CHECK (from_date IS strftime('%Y-%m-%d', from_date)),
            to_date   TEXT    NOT NULL CHECK (to_date IS strftime('%Y-%m-%d', to_date)),
            CHECK (from_date <= to_date)
        ) STRICT;

        CREATE TABLE shopping_item (
            ingredient_id TEXT    NOT NULL PRIMARY KEY REFERENCES ingredient (id) ON DELETE CASCADE,
            bought        TEXT    NOT NULL DEFAULT '0',
            amount        TEXT,
            is_removed    INTEGER NOT NULL DEFAULT 0 CHECK (is_removed IN (0, 1)),
            planned       TEXT,
            CHECK ((planned IS NULL) = (amount IS NULL AND is_removed = 0))
        ) STRICT;

        CREATE TABLE shopping_extra (
            id         TEXT    NOT NULL PRIMARY KEY CHECK (id = lower(id) AND length(id) = 36),
            position   INTEGER NOT NULL,
            name       TEXT    NOT NULL COLLATE NOCASE UNIQUE,
            is_bought  INTEGER NOT NULL DEFAULT 0 CHECK (is_bought IN (0, 1)),
            is_removed INTEGER NOT NULL DEFAULT 0 CHECK (is_removed IN (0, 1))
        ) STRICT;
        """;

    // The user's settings (D23): one row, always there. week_start is a DayOfWeek: 0 Sunday, 1 Monday.
    private const string SchemaV12 = """
        CREATE TABLE settings (
            id               INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
            shopping_days    INTEGER NOT NULL DEFAULT 7 CHECK (shopping_days BETWEEN 1 AND 999),
            shops_whole_plan INTEGER NOT NULL DEFAULT 0 CHECK (shops_whole_plan IN (0, 1)),
            includes_today   INTEGER NOT NULL DEFAULT 0 CHECK (includes_today IN (0, 1)),
            week_start       INTEGER NOT NULL DEFAULT 1 CHECK (week_start IN (0, 1))
        ) STRICT;
        INSERT INTO settings (id) VALUES (1);
        """;

    // SeedV1 lists the meal types in eating order.
    private const string OrderSeededMealTypes = """
        UPDATE meal_type SET position = o.position
        FROM (SELECT id, row_number() OVER (ORDER BY rowid) - 1 AS position FROM meal_type) AS o
        WHERE o.id = meal_type.id;
        """;

    // Frozen v6 step, run before SchemaV6: the same renaming as RenameDuplicateIngredientsV3, for dishes.
    private void RenameDuplicateDishesV6()
    {
        var taken = new HashSet<string>(
            Query("SELECT name FROM dish", r => r.GetString(0)), StringComparer.OrdinalIgnoreCase);
        var duplicates = Query(
            """
            SELECT id, name FROM (
                SELECT id, name, row_number() OVER (PARTITION BY name COLLATE NOCASE ORDER BY rowid) AS n
                FROM dish)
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
            Execute("UPDATE dish SET name = $name WHERE id = $id", ("$name", renamed), ("$id", id));
        }
    }

    // Defaults for the v1 seed rows, by fixed id: rows the user deleted are simply not there to update.
    private const string SeedV5 = """
        CREATE TEMP TABLE style_v5 (id TEXT PRIMARY KEY, color TEXT, icon TEXT);
        INSERT INTO style_v5 VALUES
            ('b9b283b7-6eea-4bc4-bf61-bd722cc41a74', 'green', 'Carrot'),
            ('1a522775-4742-4d73-b087-a4fb5a8605dc', 'red', 'Beef'),
            ('35fa4040-a223-4f2f-bd23-8dbc4e94f4d6', 'yellow', 'Milk'),
            ('c1359684-1f13-43a9-99b2-072c71642755', 'orange', 'Wheat'),
            ('5f25ed3b-c8c0-4dbb-b57b-e70a35ff8011', 'purple', 'Package'),
            ('2b58386a-1d78-4c84-b0ea-a850642a5727', 'pink', 'Flame'),
            ('769871da-a090-45c0-ab8a-ce9b2efbbe95', 'blue', 'Snowflake'),
            ('69fea21d-7a2e-472c-8b36-f92c3e0633e5', 'red', 'UtensilsCrossed'),
            ('03e2b882-3acb-455c-9bbb-379ded15ce90', 'orange', 'Sandwich'),
            ('8083b31c-8606-48f2-80b3-d5ae5e3c4603', 'yellow', 'Soup'),
            ('e9b1f991-f591-4908-906f-4bb08c5eb562', 'green', 'Salad'),
            ('e1ac35da-2bf4-491c-af71-dbc1268bc646', 'pink', 'CakeSlice'),
            ('7b52d073-baf5-4a54-a530-c1172d46e3bb', 'blue', 'CupSoda'),
            ('641bdf6d-06cf-49a9-8f21-a39b03fe860b', 'yellow', 'Sunrise'),
            ('ab324611-f457-4079-af11-bc12b248625a', 'green', 'Sun'),
            ('dc04bd9f-f805-48b0-bcf8-c478bf9478c7', 'blue', 'Moon'),
            ('f79f29a5-4f1c-4df4-9b11-6c8dfd8e3b3c', 'purple', 'Cookie');
        UPDATE ingredient_category SET color = s.color, icon = s.icon FROM style_v5 s WHERE s.id = ingredient_category.id;
        UPDATE dish_category SET color = s.color, icon = s.icon FROM style_v5 s WHERE s.id = dish_category.id;
        UPDATE meal_type SET color = s.color, icon = s.icon FROM style_v5 s WHERE s.id = meal_type.id;
        DROP TABLE style_v5;
        """;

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

    // Common ingredients on fixed ids, pointing at the v1 seed lookups. Skips a row whose unit or category
    // the user deleted, or whose name (or id) is taken, so it is safe on an existing database.
    private const string SeedV4 = """
        WITH seed (id, name, unit_id, category_id) AS (VALUES
            ('df7b3019-1b69-489c-984c-631bbf3f5846', 'Onion', '297e4751-47e8-4f6f-86d6-b79f27f38676', 'b9b283b7-6eea-4bc4-bf61-bd722cc41a74'),
            ('eb98d264-0ba5-431a-959f-89bfce6db1fa', 'Garlic', '297e4751-47e8-4f6f-86d6-b79f27f38676', 'b9b283b7-6eea-4bc4-bf61-bd722cc41a74'),
            ('9243ff64-274a-4d89-b088-7b2956112d2f', 'Tomato', '297e4751-47e8-4f6f-86d6-b79f27f38676', 'b9b283b7-6eea-4bc4-bf61-bd722cc41a74'),
            ('97c7fb7b-b8b4-4c1d-be30-856469271422', 'Potato', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', 'b9b283b7-6eea-4bc4-bf61-bd722cc41a74'),
            ('a1222813-8c17-4eaf-ab3c-a131a15b8e10', 'Carrot', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', 'b9b283b7-6eea-4bc4-bf61-bd722cc41a74'),
            ('1cdef04a-276d-4181-b682-5b6719897d9a', 'Chicken breast', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', '1a522775-4742-4d73-b087-a4fb5a8605dc'),
            ('e257492f-0db2-4790-99de-66b106b0c5dc', 'Ground beef', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', '1a522775-4742-4d73-b087-a4fb5a8605dc'),
            ('0814d91f-2d0d-42be-8796-8562ac765f5d', 'Bacon', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', '1a522775-4742-4d73-b087-a4fb5a8605dc'),
            ('74f1b056-cf51-47bb-ab3a-d0fa41c05198', 'Salmon fillet', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', '1a522775-4742-4d73-b087-a4fb5a8605dc'),
            ('79e55e89-d60c-41d2-b05f-3838eb697437', 'Eggs', '297e4751-47e8-4f6f-86d6-b79f27f38676', '35fa4040-a223-4f2f-bd23-8dbc4e94f4d6'),
            ('e69a02f4-0c53-407b-9a12-4b8f6a47e929', 'Milk', 'ddc2430f-2559-496c-8fe0-43f1abff6887', '35fa4040-a223-4f2f-bd23-8dbc4e94f4d6'),
            ('29ea37fe-10df-4db5-946a-698b456a264d', 'Butter', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', '35fa4040-a223-4f2f-bd23-8dbc4e94f4d6'),
            ('58deb313-bdbb-4d39-8486-da404a71c369', 'Cheddar cheese', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', '35fa4040-a223-4f2f-bd23-8dbc4e94f4d6'),
            ('e4dbdac6-96e2-4b6a-8e2b-6716e54a4644', 'Rice', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', 'c1359684-1f13-43a9-99b2-072c71642755'),
            ('ff6ff6b3-8236-4b26-933c-e4b2f42ea74c', 'Pasta', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', 'c1359684-1f13-43a9-99b2-072c71642755'),
            ('77670b85-ebd3-49bf-a4af-ecdcd051b282', 'Bread', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', 'c1359684-1f13-43a9-99b2-072c71642755'),
            ('bfc4f31e-d667-4f8e-a86b-c5351d085fb0', 'Flour', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', 'c1359684-1f13-43a9-99b2-072c71642755'),
            ('9abcee64-d286-4209-b2dd-e0f0e4960657', 'Olive oil', 'ddc2430f-2559-496c-8fe0-43f1abff6887', '5f25ed3b-c8c0-4dbb-b57b-e70a35ff8011'),
            ('82b412d7-ccd7-439c-9b2d-46e07c1d229c', 'Sugar', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', '5f25ed3b-c8c0-4dbb-b57b-e70a35ff8011'),
            ('71581d8d-c0d5-49d3-a02f-9bb1ef588880', 'Canned tomatoes', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', '5f25ed3b-c8c0-4dbb-b57b-e70a35ff8011'),
            ('002da633-76b6-466c-9e34-307165b34301', 'Chicken stock', 'ddc2430f-2559-496c-8fe0-43f1abff6887', '5f25ed3b-c8c0-4dbb-b57b-e70a35ff8011'),
            ('7a781ebf-703d-4f08-a4a4-8177e2504b07', 'Salt', '4374b9c0-f1df-44e3-8557-54f4a485131e', '2b58386a-1d78-4c84-b0ea-a850642a5727'),
            ('9d1d3781-0cd6-424b-b80a-7b35574c3eb8', 'Black pepper', '4374b9c0-f1df-44e3-8557-54f4a485131e', '2b58386a-1d78-4c84-b0ea-a850642a5727'),
            ('7a1cf8fe-3c39-4036-ae41-a24a5d83052d', 'Soy sauce', 'fc41ed19-325b-47e7-b177-461e83dc7383', '2b58386a-1d78-4c84-b0ea-a850642a5727'),
            ('31851833-ac22-4012-a4a0-47eca82b6188', 'Frozen peas', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', '769871da-a090-45c0-ab8a-ce9b2efbbe95'))
        INSERT INTO ingredient (id, name, unit_id, category_id)
        SELECT id, name, unit_id, category_id FROM seed
        WHERE EXISTS (SELECT 1 FROM unit WHERE unit.id = seed.unit_id)
          AND EXISTS (SELECT 1 FROM ingredient_category WHERE ingredient_category.id = seed.category_id)
        ON CONFLICT DO NOTHING;
        """;

    // 23 staple dishes on fixed ids (D17), at least 3 per dish category, plus 8 ingredients they need beyond the
    // v4 ones (bringing every ingredient category to at least 3). Runs once, so deletions stick. A dish whose name is taken is skipped;
    // otherwise everything it needs is linked up: each ingredient, unit and category is found by its seeded id,
    // else by name (the user's own), else added back as seeded (with its v5 colour and icon).
    private const string SeedV7 = """
        CREATE TEMP TABLE unit_v7 (id TEXT PRIMARY KEY, name TEXT);
        CREATE TEMP TABLE ingredient_category_v7 (id TEXT PRIMARY KEY, name TEXT, color TEXT, icon TEXT);
        CREATE TEMP TABLE dish_category_v7 (id TEXT PRIMARY KEY, name TEXT, color TEXT, icon TEXT);
        CREATE TEMP TABLE ingredient_v7 (id TEXT PRIMARY KEY, name TEXT, unit_id TEXT, category_id TEXT);
        CREATE TEMP TABLE dish_v7 (id TEXT PRIMARY KEY, name TEXT, category_id TEXT);
        CREATE TEMP TABLE dish_ingredient_v7 (dish_id TEXT, position INTEGER, ingredient_id TEXT, amount TEXT);
        INSERT INTO unit_v7 VALUES
            ('297e4751-47e8-4f6f-86d6-b79f27f38676', 'pcs'),
            ('4374b9c0-f1df-44e3-8557-54f4a485131e', 'tsp'),
            ('ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', 'g'),
            ('ddc2430f-2559-496c-8fe0-43f1abff6887', 'ml'),
            ('fc41ed19-325b-47e7-b177-461e83dc7383', 'tbsp');
        INSERT INTO ingredient_category_v7 VALUES
            ('1a522775-4742-4d73-b087-a4fb5a8605dc', 'Meat & Fish', 'red', 'Beef'),
            ('2b58386a-1d78-4c84-b0ea-a850642a5727', 'Spices & Condiments', 'pink', 'Flame'),
            ('35fa4040-a223-4f2f-bd23-8dbc4e94f4d6', 'Dairy & Eggs', 'yellow', 'Milk'),
            ('5f25ed3b-c8c0-4dbb-b57b-e70a35ff8011', 'Pantry', 'purple', 'Package'),
            ('769871da-a090-45c0-ab8a-ce9b2efbbe95', 'Frozen', 'blue', 'Snowflake'),
            ('b9b283b7-6eea-4bc4-bf61-bd722cc41a74', 'Produce', 'green', 'Carrot'),
            ('c1359684-1f13-43a9-99b2-072c71642755', 'Grains & Bakery', 'orange', 'Wheat');
        INSERT INTO dish_category_v7 VALUES
            ('03e2b882-3acb-455c-9bbb-379ded15ce90', 'Side', 'orange', 'Sandwich'),
            ('69fea21d-7a2e-472c-8b36-f92c3e0633e5', 'Main', 'red', 'UtensilsCrossed'),
            ('8083b31c-8606-48f2-80b3-d5ae5e3c4603', 'Soup', 'yellow', 'Soup'),
            ('e1ac35da-2bf4-491c-af71-dbc1268bc646', 'Dessert', 'pink', 'CakeSlice'),
            ('e9b1f991-f591-4908-906f-4bb08c5eb562', 'Salad', 'green', 'Salad'),
            ('7b52d073-baf5-4a54-a530-c1172d46e3bb', 'Drink', 'blue', 'CupSoda');
        INSERT INTO ingredient_v7 VALUES
            ('df7b3019-1b69-489c-984c-631bbf3f5846', 'Onion', '297e4751-47e8-4f6f-86d6-b79f27f38676', 'b9b283b7-6eea-4bc4-bf61-bd722cc41a74'),
            ('eb98d264-0ba5-431a-959f-89bfce6db1fa', 'Garlic', '297e4751-47e8-4f6f-86d6-b79f27f38676', 'b9b283b7-6eea-4bc4-bf61-bd722cc41a74'),
            ('9243ff64-274a-4d89-b088-7b2956112d2f', 'Tomato', '297e4751-47e8-4f6f-86d6-b79f27f38676', 'b9b283b7-6eea-4bc4-bf61-bd722cc41a74'),
            ('97c7fb7b-b8b4-4c1d-be30-856469271422', 'Potato', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', 'b9b283b7-6eea-4bc4-bf61-bd722cc41a74'),
            ('a1222813-8c17-4eaf-ab3c-a131a15b8e10', 'Carrot', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', 'b9b283b7-6eea-4bc4-bf61-bd722cc41a74'),
            ('1cdef04a-276d-4181-b682-5b6719897d9a', 'Chicken breast', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', '1a522775-4742-4d73-b087-a4fb5a8605dc'),
            ('e257492f-0db2-4790-99de-66b106b0c5dc', 'Ground beef', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', '1a522775-4742-4d73-b087-a4fb5a8605dc'),
            ('0814d91f-2d0d-42be-8796-8562ac765f5d', 'Bacon', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', '1a522775-4742-4d73-b087-a4fb5a8605dc'),
            ('74f1b056-cf51-47bb-ab3a-d0fa41c05198', 'Salmon fillet', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', '1a522775-4742-4d73-b087-a4fb5a8605dc'),
            ('79e55e89-d60c-41d2-b05f-3838eb697437', 'Eggs', '297e4751-47e8-4f6f-86d6-b79f27f38676', '35fa4040-a223-4f2f-bd23-8dbc4e94f4d6'),
            ('e69a02f4-0c53-407b-9a12-4b8f6a47e929', 'Milk', 'ddc2430f-2559-496c-8fe0-43f1abff6887', '35fa4040-a223-4f2f-bd23-8dbc4e94f4d6'),
            ('29ea37fe-10df-4db5-946a-698b456a264d', 'Butter', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', '35fa4040-a223-4f2f-bd23-8dbc4e94f4d6'),
            ('58deb313-bdbb-4d39-8486-da404a71c369', 'Cheddar cheese', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', '35fa4040-a223-4f2f-bd23-8dbc4e94f4d6'),
            ('e4dbdac6-96e2-4b6a-8e2b-6716e54a4644', 'Rice', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', 'c1359684-1f13-43a9-99b2-072c71642755'),
            ('ff6ff6b3-8236-4b26-933c-e4b2f42ea74c', 'Pasta', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', 'c1359684-1f13-43a9-99b2-072c71642755'),
            ('77670b85-ebd3-49bf-a4af-ecdcd051b282', 'Bread', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', 'c1359684-1f13-43a9-99b2-072c71642755'),
            ('bfc4f31e-d667-4f8e-a86b-c5351d085fb0', 'Flour', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', 'c1359684-1f13-43a9-99b2-072c71642755'),
            ('9abcee64-d286-4209-b2dd-e0f0e4960657', 'Olive oil', 'ddc2430f-2559-496c-8fe0-43f1abff6887', '5f25ed3b-c8c0-4dbb-b57b-e70a35ff8011'),
            ('82b412d7-ccd7-439c-9b2d-46e07c1d229c', 'Sugar', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', '5f25ed3b-c8c0-4dbb-b57b-e70a35ff8011'),
            ('71581d8d-c0d5-49d3-a02f-9bb1ef588880', 'Canned tomatoes', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', '5f25ed3b-c8c0-4dbb-b57b-e70a35ff8011'),
            ('002da633-76b6-466c-9e34-307165b34301', 'Chicken stock', 'ddc2430f-2559-496c-8fe0-43f1abff6887', '5f25ed3b-c8c0-4dbb-b57b-e70a35ff8011'),
            ('7a781ebf-703d-4f08-a4a4-8177e2504b07', 'Salt', '4374b9c0-f1df-44e3-8557-54f4a485131e', '2b58386a-1d78-4c84-b0ea-a850642a5727'),
            ('9d1d3781-0cd6-424b-b80a-7b35574c3eb8', 'Black pepper', '4374b9c0-f1df-44e3-8557-54f4a485131e', '2b58386a-1d78-4c84-b0ea-a850642a5727'),
            ('7a1cf8fe-3c39-4036-ae41-a24a5d83052d', 'Soy sauce', 'fc41ed19-325b-47e7-b177-461e83dc7383', '2b58386a-1d78-4c84-b0ea-a850642a5727'),
            ('31851833-ac22-4012-a4a0-47eca82b6188', 'Frozen peas', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', '769871da-a090-45c0-ab8a-ce9b2efbbe95'),
            ('de7dcf3d-17fd-4c57-8655-38857e1aa5ab', 'Lettuce', '297e4751-47e8-4f6f-86d6-b79f27f38676', 'b9b283b7-6eea-4bc4-bf61-bd722cc41a74'),
            ('da1257e1-6198-4ca8-9ecf-779671f39c04', 'Cucumber', '297e4751-47e8-4f6f-86d6-b79f27f38676', 'b9b283b7-6eea-4bc4-bf61-bd722cc41a74'),
            ('c455c6d8-fbcb-4bf5-9532-a804faeaf01f', 'Lemon', '297e4751-47e8-4f6f-86d6-b79f27f38676', 'b9b283b7-6eea-4bc4-bf61-bd722cc41a74'),
            ('29ad922d-a206-4103-a8b7-1ef547fd9f27', 'Banana', '297e4751-47e8-4f6f-86d6-b79f27f38676', 'b9b283b7-6eea-4bc4-bf61-bd722cc41a74'),
            ('8533946a-cc68-4296-9aeb-4b13b4294661', 'Cocoa powder', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', '5f25ed3b-c8c0-4dbb-b57b-e70a35ff8011'),
            ('2115b997-c556-4fa2-9f5a-a298c6aa1e4f', 'Honey', 'fc41ed19-325b-47e7-b177-461e83dc7383', '5f25ed3b-c8c0-4dbb-b57b-e70a35ff8011'),
            ('4749bc22-0540-40d0-ae83-0059fb655e8d', 'Frozen berries', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', '769871da-a090-45c0-ab8a-ce9b2efbbe95'),
            ('8eed43f4-aafc-432f-bb9f-a2b6e74f7cff', 'Ice cream', 'ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', '769871da-a090-45c0-ab8a-ce9b2efbbe95');
        INSERT INTO dish_v7 VALUES
            ('9be58327-ac9d-4c5e-86bb-198bf46902f6', 'Omelette', '69fea21d-7a2e-472c-8b36-f92c3e0633e5'),
            ('79cfd7bd-f251-4392-b751-a1c50a3010f3', 'Bacon and eggs', '69fea21d-7a2e-472c-8b36-f92c3e0633e5'),
            ('d9ec5469-366e-414b-84f4-646f28159edb', 'Grilled cheese sandwich', '69fea21d-7a2e-472c-8b36-f92c3e0633e5'),
            ('36324c25-1c54-4ad8-be01-cfd574f832a7', 'Tomato pasta', '69fea21d-7a2e-472c-8b36-f92c3e0633e5'),
            ('ce4d3f0d-d02e-4d99-8243-23523d6d5e44', 'Spaghetti bolognese', '69fea21d-7a2e-472c-8b36-f92c3e0633e5'),
            ('285f7d58-109f-48a6-ab74-af3048ff601e', 'Fried rice', '69fea21d-7a2e-472c-8b36-f92c3e0633e5'),
            ('be8ab162-c0b5-4fd2-8b80-66d4296ba41b', 'Chicken and rice', '69fea21d-7a2e-472c-8b36-f92c3e0633e5'),
            ('b353dc8d-0900-46fc-ba8b-cf2d12832588', 'Baked salmon with potatoes', '69fea21d-7a2e-472c-8b36-f92c3e0633e5'),
            ('f7c70125-2332-43d9-8422-0b5ebf9865a1', 'Mashed potatoes', '03e2b882-3acb-455c-9bbb-379ded15ce90'),
            ('9ae55a9f-8bfb-447b-ac93-9ae064e34142', 'Peas and carrots', '03e2b882-3acb-455c-9bbb-379ded15ce90'),
            ('eb8caa0c-63a6-4b18-8d36-e9492553bf5c', 'Vegetable soup', '8083b31c-8606-48f2-80b3-d5ae5e3c4603'),
            ('3eac89c1-20c2-4e96-9317-40df599a2954', 'Tomato soup', '8083b31c-8606-48f2-80b3-d5ae5e3c4603'),
            ('48403651-0635-4c90-93de-359cd681a70d', 'Chicken salad', 'e9b1f991-f591-4908-906f-4bb08c5eb562'),
            ('d7499e0d-d70e-4e1c-8b58-fac1c0ce2174', 'Tomato salad', 'e9b1f991-f591-4908-906f-4bb08c5eb562'),
            ('fd8d36ad-6b6e-44a6-aae1-2f34187e52c6', 'Pancakes', 'e1ac35da-2bf4-491c-af71-dbc1268bc646'),
            ('80c7caa1-a191-4099-af63-22814cbe7560', 'Garlic bread', '03e2b882-3acb-455c-9bbb-379ded15ce90'),
            ('aa427cfe-1d8c-47bc-9ad0-391cee47d329', 'Chicken noodle soup', '8083b31c-8606-48f2-80b3-d5ae5e3c4603'),
            ('b84a5fbe-0c47-46f0-891e-135ff3c8e529', 'Green salad', 'e9b1f991-f591-4908-906f-4bb08c5eb562'),
            ('107b6841-4d3f-4739-bcac-a13cf640f19d', 'Chocolate mug cake', 'e1ac35da-2bf4-491c-af71-dbc1268bc646'),
            ('cdcbcc92-5f94-47f5-bbfb-0ea39fa99a3a', 'Berry crumble', 'e1ac35da-2bf4-491c-af71-dbc1268bc646'),
            ('3c632a82-cf59-47d3-bde3-764140907df7', 'Hot chocolate', '7b52d073-baf5-4a54-a530-c1172d46e3bb'),
            ('e6c7b025-ff55-4210-8085-088c9cc76b15', 'Berry smoothie', '7b52d073-baf5-4a54-a530-c1172d46e3bb'),
            ('9a702e63-59bf-4964-ad41-d1b2c926199f', 'Banana milkshake', '7b52d073-baf5-4a54-a530-c1172d46e3bb');
        INSERT INTO dish_ingredient_v7 VALUES
            ('9be58327-ac9d-4c5e-86bb-198bf46902f6', 0, '79e55e89-d60c-41d2-b05f-3838eb697437', '3'),
            ('9be58327-ac9d-4c5e-86bb-198bf46902f6', 1, 'e69a02f4-0c53-407b-9a12-4b8f6a47e929', '30'),
            ('9be58327-ac9d-4c5e-86bb-198bf46902f6', 2, '29ea37fe-10df-4db5-946a-698b456a264d', '10'),
            ('9be58327-ac9d-4c5e-86bb-198bf46902f6', 3, '58deb313-bdbb-4d39-8486-da404a71c369', '30'),
            ('9be58327-ac9d-4c5e-86bb-198bf46902f6', 4, '7a781ebf-703d-4f08-a4a4-8177e2504b07', '0.25'),
            ('9be58327-ac9d-4c5e-86bb-198bf46902f6', 5, '9d1d3781-0cd6-424b-b80a-7b35574c3eb8', '0.25'),
            ('79cfd7bd-f251-4392-b751-a1c50a3010f3', 0, '0814d91f-2d0d-42be-8796-8562ac765f5d', '100'),
            ('79cfd7bd-f251-4392-b751-a1c50a3010f3', 1, '79e55e89-d60c-41d2-b05f-3838eb697437', '2'),
            ('79cfd7bd-f251-4392-b751-a1c50a3010f3', 2, '77670b85-ebd3-49bf-a4af-ecdcd051b282', '60'),
            ('d9ec5469-366e-414b-84f4-646f28159edb', 0, '77670b85-ebd3-49bf-a4af-ecdcd051b282', '100'),
            ('d9ec5469-366e-414b-84f4-646f28159edb', 1, '58deb313-bdbb-4d39-8486-da404a71c369', '60'),
            ('d9ec5469-366e-414b-84f4-646f28159edb', 2, '29ea37fe-10df-4db5-946a-698b456a264d', '15'),
            ('36324c25-1c54-4ad8-be01-cfd574f832a7', 0, 'ff6ff6b3-8236-4b26-933c-e4b2f42ea74c', '200'),
            ('36324c25-1c54-4ad8-be01-cfd574f832a7', 1, '71581d8d-c0d5-49d3-a02f-9bb1ef588880', '400'),
            ('36324c25-1c54-4ad8-be01-cfd574f832a7', 2, 'df7b3019-1b69-489c-984c-631bbf3f5846', '1'),
            ('36324c25-1c54-4ad8-be01-cfd574f832a7', 3, 'eb98d264-0ba5-431a-959f-89bfce6db1fa', '2'),
            ('36324c25-1c54-4ad8-be01-cfd574f832a7', 4, '9abcee64-d286-4209-b2dd-e0f0e4960657', '15'),
            ('36324c25-1c54-4ad8-be01-cfd574f832a7', 5, '7a781ebf-703d-4f08-a4a4-8177e2504b07', '0.5'),
            ('ce4d3f0d-d02e-4d99-8243-23523d6d5e44', 0, 'ff6ff6b3-8236-4b26-933c-e4b2f42ea74c', '200'),
            ('ce4d3f0d-d02e-4d99-8243-23523d6d5e44', 1, 'e257492f-0db2-4790-99de-66b106b0c5dc', '250'),
            ('ce4d3f0d-d02e-4d99-8243-23523d6d5e44', 2, '71581d8d-c0d5-49d3-a02f-9bb1ef588880', '400'),
            ('ce4d3f0d-d02e-4d99-8243-23523d6d5e44', 3, 'df7b3019-1b69-489c-984c-631bbf3f5846', '1'),
            ('ce4d3f0d-d02e-4d99-8243-23523d6d5e44', 4, 'eb98d264-0ba5-431a-959f-89bfce6db1fa', '2'),
            ('ce4d3f0d-d02e-4d99-8243-23523d6d5e44', 5, 'a1222813-8c17-4eaf-ab3c-a131a15b8e10', '80'),
            ('ce4d3f0d-d02e-4d99-8243-23523d6d5e44', 6, '9abcee64-d286-4209-b2dd-e0f0e4960657', '15'),
            ('285f7d58-109f-48a6-ab74-af3048ff601e', 0, 'e4dbdac6-96e2-4b6a-8e2b-6716e54a4644', '200'),
            ('285f7d58-109f-48a6-ab74-af3048ff601e', 1, '79e55e89-d60c-41d2-b05f-3838eb697437', '2'),
            ('285f7d58-109f-48a6-ab74-af3048ff601e', 2, '31851833-ac22-4012-a4a0-47eca82b6188', '80'),
            ('285f7d58-109f-48a6-ab74-af3048ff601e', 3, 'a1222813-8c17-4eaf-ab3c-a131a15b8e10', '60'),
            ('285f7d58-109f-48a6-ab74-af3048ff601e', 4, 'df7b3019-1b69-489c-984c-631bbf3f5846', '1'),
            ('285f7d58-109f-48a6-ab74-af3048ff601e', 5, '7a1cf8fe-3c39-4036-ae41-a24a5d83052d', '2'),
            ('285f7d58-109f-48a6-ab74-af3048ff601e', 6, '9abcee64-d286-4209-b2dd-e0f0e4960657', '15'),
            ('be8ab162-c0b5-4fd2-8b80-66d4296ba41b', 0, '1cdef04a-276d-4181-b682-5b6719897d9a', '300'),
            ('be8ab162-c0b5-4fd2-8b80-66d4296ba41b', 1, 'e4dbdac6-96e2-4b6a-8e2b-6716e54a4644', '200'),
            ('be8ab162-c0b5-4fd2-8b80-66d4296ba41b', 2, '002da633-76b6-466c-9e34-307165b34301', '400'),
            ('be8ab162-c0b5-4fd2-8b80-66d4296ba41b', 3, 'df7b3019-1b69-489c-984c-631bbf3f5846', '1'),
            ('be8ab162-c0b5-4fd2-8b80-66d4296ba41b', 4, 'eb98d264-0ba5-431a-959f-89bfce6db1fa', '2'),
            ('be8ab162-c0b5-4fd2-8b80-66d4296ba41b', 5, '7a781ebf-703d-4f08-a4a4-8177e2504b07', '0.5'),
            ('b353dc8d-0900-46fc-ba8b-cf2d12832588', 0, '74f1b056-cf51-47bb-ab3a-d0fa41c05198', '300'),
            ('b353dc8d-0900-46fc-ba8b-cf2d12832588', 1, '97c7fb7b-b8b4-4c1d-be30-856469271422', '400'),
            ('b353dc8d-0900-46fc-ba8b-cf2d12832588', 2, '9abcee64-d286-4209-b2dd-e0f0e4960657', '20'),
            ('b353dc8d-0900-46fc-ba8b-cf2d12832588', 3, 'eb98d264-0ba5-431a-959f-89bfce6db1fa', '2'),
            ('b353dc8d-0900-46fc-ba8b-cf2d12832588', 4, '7a781ebf-703d-4f08-a4a4-8177e2504b07', '0.5'),
            ('b353dc8d-0900-46fc-ba8b-cf2d12832588', 5, '9d1d3781-0cd6-424b-b80a-7b35574c3eb8', '0.25'),
            ('f7c70125-2332-43d9-8422-0b5ebf9865a1', 0, '97c7fb7b-b8b4-4c1d-be30-856469271422', '600'),
            ('f7c70125-2332-43d9-8422-0b5ebf9865a1', 1, 'e69a02f4-0c53-407b-9a12-4b8f6a47e929', '100'),
            ('f7c70125-2332-43d9-8422-0b5ebf9865a1', 2, '29ea37fe-10df-4db5-946a-698b456a264d', '40'),
            ('f7c70125-2332-43d9-8422-0b5ebf9865a1', 3, '7a781ebf-703d-4f08-a4a4-8177e2504b07', '0.5'),
            ('9ae55a9f-8bfb-447b-ac93-9ae064e34142', 0, '31851833-ac22-4012-a4a0-47eca82b6188', '200'),
            ('9ae55a9f-8bfb-447b-ac93-9ae064e34142', 1, 'a1222813-8c17-4eaf-ab3c-a131a15b8e10', '150'),
            ('9ae55a9f-8bfb-447b-ac93-9ae064e34142', 2, '29ea37fe-10df-4db5-946a-698b456a264d', '15'),
            ('9ae55a9f-8bfb-447b-ac93-9ae064e34142', 3, '7a781ebf-703d-4f08-a4a4-8177e2504b07', '0.25'),
            ('eb8caa0c-63a6-4b18-8d36-e9492553bf5c', 0, '97c7fb7b-b8b4-4c1d-be30-856469271422', '300'),
            ('eb8caa0c-63a6-4b18-8d36-e9492553bf5c', 1, 'a1222813-8c17-4eaf-ab3c-a131a15b8e10', '150'),
            ('eb8caa0c-63a6-4b18-8d36-e9492553bf5c', 2, 'df7b3019-1b69-489c-984c-631bbf3f5846', '1'),
            ('eb8caa0c-63a6-4b18-8d36-e9492553bf5c', 3, '9243ff64-274a-4d89-b088-7b2956112d2f', '2'),
            ('eb8caa0c-63a6-4b18-8d36-e9492553bf5c', 4, 'eb98d264-0ba5-431a-959f-89bfce6db1fa', '2'),
            ('eb8caa0c-63a6-4b18-8d36-e9492553bf5c', 5, '002da633-76b6-466c-9e34-307165b34301', '1000'),
            ('eb8caa0c-63a6-4b18-8d36-e9492553bf5c', 6, '7a781ebf-703d-4f08-a4a4-8177e2504b07', '1'),
            ('3eac89c1-20c2-4e96-9317-40df599a2954', 0, '71581d8d-c0d5-49d3-a02f-9bb1ef588880', '800'),
            ('3eac89c1-20c2-4e96-9317-40df599a2954', 1, 'df7b3019-1b69-489c-984c-631bbf3f5846', '1'),
            ('3eac89c1-20c2-4e96-9317-40df599a2954', 2, 'eb98d264-0ba5-431a-959f-89bfce6db1fa', '2'),
            ('3eac89c1-20c2-4e96-9317-40df599a2954', 3, '002da633-76b6-466c-9e34-307165b34301', '500'),
            ('3eac89c1-20c2-4e96-9317-40df599a2954', 4, '29ea37fe-10df-4db5-946a-698b456a264d', '20'),
            ('3eac89c1-20c2-4e96-9317-40df599a2954', 5, '82b412d7-ccd7-439c-9b2d-46e07c1d229c', '5'),
            ('48403651-0635-4c90-93de-359cd681a70d', 0, '1cdef04a-276d-4181-b682-5b6719897d9a', '250'),
            ('48403651-0635-4c90-93de-359cd681a70d', 1, '9243ff64-274a-4d89-b088-7b2956112d2f', '2'),
            ('48403651-0635-4c90-93de-359cd681a70d', 2, '9abcee64-d286-4209-b2dd-e0f0e4960657', '15'),
            ('48403651-0635-4c90-93de-359cd681a70d', 3, '7a781ebf-703d-4f08-a4a4-8177e2504b07', '0.25'),
            ('48403651-0635-4c90-93de-359cd681a70d', 4, '9d1d3781-0cd6-424b-b80a-7b35574c3eb8', '0.25'),
            ('d7499e0d-d70e-4e1c-8b58-fac1c0ce2174', 0, '9243ff64-274a-4d89-b088-7b2956112d2f', '4'),
            ('d7499e0d-d70e-4e1c-8b58-fac1c0ce2174', 1, 'df7b3019-1b69-489c-984c-631bbf3f5846', '0.5'),
            ('d7499e0d-d70e-4e1c-8b58-fac1c0ce2174', 2, '9abcee64-d286-4209-b2dd-e0f0e4960657', '20'),
            ('d7499e0d-d70e-4e1c-8b58-fac1c0ce2174', 3, '7a781ebf-703d-4f08-a4a4-8177e2504b07', '0.25'),
            ('d7499e0d-d70e-4e1c-8b58-fac1c0ce2174', 4, '9d1d3781-0cd6-424b-b80a-7b35574c3eb8', '0.25'),
            ('fd8d36ad-6b6e-44a6-aae1-2f34187e52c6', 0, 'bfc4f31e-d667-4f8e-a86b-c5351d085fb0', '125'),
            ('fd8d36ad-6b6e-44a6-aae1-2f34187e52c6', 1, 'e69a02f4-0c53-407b-9a12-4b8f6a47e929', '250'),
            ('fd8d36ad-6b6e-44a6-aae1-2f34187e52c6', 2, '79e55e89-d60c-41d2-b05f-3838eb697437', '1'),
            ('fd8d36ad-6b6e-44a6-aae1-2f34187e52c6', 3, '82b412d7-ccd7-439c-9b2d-46e07c1d229c', '15'),
            ('fd8d36ad-6b6e-44a6-aae1-2f34187e52c6', 4, '29ea37fe-10df-4db5-946a-698b456a264d', '20'),
            ('fd8d36ad-6b6e-44a6-aae1-2f34187e52c6', 5, '7a781ebf-703d-4f08-a4a4-8177e2504b07', '0.25'),
            ('80c7caa1-a191-4099-af63-22814cbe7560', 0, '77670b85-ebd3-49bf-a4af-ecdcd051b282', '100'),
            ('80c7caa1-a191-4099-af63-22814cbe7560', 1, '29ea37fe-10df-4db5-946a-698b456a264d', '30'),
            ('80c7caa1-a191-4099-af63-22814cbe7560', 2, 'eb98d264-0ba5-431a-959f-89bfce6db1fa', '2'),
            ('aa427cfe-1d8c-47bc-9ad0-391cee47d329', 0, '1cdef04a-276d-4181-b682-5b6719897d9a', '200'),
            ('aa427cfe-1d8c-47bc-9ad0-391cee47d329', 1, 'ff6ff6b3-8236-4b26-933c-e4b2f42ea74c', '80'),
            ('aa427cfe-1d8c-47bc-9ad0-391cee47d329', 2, 'a1222813-8c17-4eaf-ab3c-a131a15b8e10', '100'),
            ('aa427cfe-1d8c-47bc-9ad0-391cee47d329', 3, 'df7b3019-1b69-489c-984c-631bbf3f5846', '1'),
            ('aa427cfe-1d8c-47bc-9ad0-391cee47d329', 4, '002da633-76b6-466c-9e34-307165b34301', '1000'),
            ('aa427cfe-1d8c-47bc-9ad0-391cee47d329', 5, '7a781ebf-703d-4f08-a4a4-8177e2504b07', '1'),
            ('b84a5fbe-0c47-46f0-891e-135ff3c8e529', 0, 'de7dcf3d-17fd-4c57-8655-38857e1aa5ab', '1'),
            ('b84a5fbe-0c47-46f0-891e-135ff3c8e529', 1, 'da1257e1-6198-4ca8-9ecf-779671f39c04', '1'),
            ('b84a5fbe-0c47-46f0-891e-135ff3c8e529', 2, '9243ff64-274a-4d89-b088-7b2956112d2f', '2'),
            ('b84a5fbe-0c47-46f0-891e-135ff3c8e529', 3, '9abcee64-d286-4209-b2dd-e0f0e4960657', '15'),
            ('b84a5fbe-0c47-46f0-891e-135ff3c8e529', 4, 'c455c6d8-fbcb-4bf5-9532-a804faeaf01f', '0.5'),
            ('b84a5fbe-0c47-46f0-891e-135ff3c8e529', 5, '7a781ebf-703d-4f08-a4a4-8177e2504b07', '0.25'),
            ('107b6841-4d3f-4739-bcac-a13cf640f19d', 0, 'bfc4f31e-d667-4f8e-a86b-c5351d085fb0', '40'),
            ('107b6841-4d3f-4739-bcac-a13cf640f19d', 1, '82b412d7-ccd7-439c-9b2d-46e07c1d229c', '30'),
            ('107b6841-4d3f-4739-bcac-a13cf640f19d', 2, '8533946a-cc68-4296-9aeb-4b13b4294661', '15'),
            ('107b6841-4d3f-4739-bcac-a13cf640f19d', 3, 'e69a02f4-0c53-407b-9a12-4b8f6a47e929', '45'),
            ('107b6841-4d3f-4739-bcac-a13cf640f19d', 4, '29ea37fe-10df-4db5-946a-698b456a264d', '20'),
            ('107b6841-4d3f-4739-bcac-a13cf640f19d', 5, '79e55e89-d60c-41d2-b05f-3838eb697437', '1'),
            ('cdcbcc92-5f94-47f5-bbfb-0ea39fa99a3a', 0, '4749bc22-0540-40d0-ae83-0059fb655e8d', '400'),
            ('cdcbcc92-5f94-47f5-bbfb-0ea39fa99a3a', 1, 'bfc4f31e-d667-4f8e-a86b-c5351d085fb0', '100'),
            ('cdcbcc92-5f94-47f5-bbfb-0ea39fa99a3a', 2, '29ea37fe-10df-4db5-946a-698b456a264d', '75'),
            ('cdcbcc92-5f94-47f5-bbfb-0ea39fa99a3a', 3, '82b412d7-ccd7-439c-9b2d-46e07c1d229c', '75'),
            ('3c632a82-cf59-47d3-bde3-764140907df7', 0, 'e69a02f4-0c53-407b-9a12-4b8f6a47e929', '250'),
            ('3c632a82-cf59-47d3-bde3-764140907df7', 1, '8533946a-cc68-4296-9aeb-4b13b4294661', '15'),
            ('3c632a82-cf59-47d3-bde3-764140907df7', 2, '82b412d7-ccd7-439c-9b2d-46e07c1d229c', '10'),
            ('e6c7b025-ff55-4210-8085-088c9cc76b15', 0, '4749bc22-0540-40d0-ae83-0059fb655e8d', '150'),
            ('e6c7b025-ff55-4210-8085-088c9cc76b15', 1, '29ad922d-a206-4103-a8b7-1ef547fd9f27', '1'),
            ('e6c7b025-ff55-4210-8085-088c9cc76b15', 2, 'e69a02f4-0c53-407b-9a12-4b8f6a47e929', '200'),
            ('e6c7b025-ff55-4210-8085-088c9cc76b15', 3, '2115b997-c556-4fa2-9f5a-a298c6aa1e4f', '1'),
            ('9a702e63-59bf-4964-ad41-d1b2c926199f', 0, '8eed43f4-aafc-432f-bb9f-a2b6e74f7cff', '150'),
            ('9a702e63-59bf-4964-ad41-d1b2c926199f', 1, 'e69a02f4-0c53-407b-9a12-4b8f6a47e929', '150'),
            ('9a702e63-59bf-4964-ad41-d1b2c926199f', 2, '29ad922d-a206-4103-a8b7-1ef547fd9f27', '1');

        -- Only dishes whose name is free are seeded, and only what they use is needed.
        DELETE FROM dish_v7 WHERE EXISTS (SELECT 1 FROM dish d WHERE d.name = dish_v7.name COLLATE NOCASE);
        DELETE FROM dish_ingredient_v7 WHERE dish_id NOT IN (SELECT id FROM dish_v7);

        -- Ingredients the dishes use that the user has neither by id nor by name.
        CREATE TEMP TABLE missing_v7 AS
        SELECT s.* FROM ingredient_v7 s
        WHERE s.id IN (SELECT ingredient_id FROM dish_ingredient_v7)
          AND NOT EXISTS (SELECT 1 FROM ingredient i WHERE i.id = s.id OR i.name = s.name COLLATE NOCASE);

        -- Their units and categories, then the dishes' categories: added back unless found by id or name.
        INSERT INTO unit (id, name)
        SELECT id, name FROM unit_v7 WHERE id IN (SELECT unit_id FROM missing_v7)
        ON CONFLICT DO NOTHING;
        INSERT INTO ingredient_category (id, name, color, icon)
        SELECT id, name, color, icon FROM ingredient_category_v7 WHERE id IN (SELECT category_id FROM missing_v7)
        ON CONFLICT DO NOTHING;
        INSERT INTO dish_category (id, name, color, icon)
        SELECT id, name, color, icon FROM dish_category_v7 WHERE id IN (SELECT category_id FROM dish_v7)
        ON CONFLICT DO NOTHING;

        INSERT INTO ingredient (id, name, unit_id, category_id)
        SELECT s.id, s.name,
            coalesce((SELECT id FROM unit WHERE id = s.unit_id),
                     (SELECT u.id FROM unit u JOIN unit_v7 v ON v.id = s.unit_id WHERE u.name = v.name COLLATE NOCASE)),
            coalesce((SELECT id FROM ingredient_category WHERE id = s.category_id),
                     (SELECT c.id FROM ingredient_category c JOIN ingredient_category_v7 v ON v.id = s.category_id
                      WHERE c.name = v.name COLLATE NOCASE))
        FROM missing_v7 s;

        INSERT INTO dish (id, name, category_id)
        SELECT s.id, s.name,
            coalesce((SELECT id FROM dish_category WHERE id = s.category_id),
                     (SELECT c.id FROM dish_category c JOIN dish_category_v7 v ON v.id = s.category_id
                      WHERE c.name = v.name COLLATE NOCASE))
        FROM dish_v7 s;

        INSERT INTO dish_ingredient (dish_id, position, ingredient_id, amount)
        SELECT l.dish_id, l.position,
            coalesce((SELECT id FROM ingredient WHERE id = l.ingredient_id),
                     (SELECT i.id FROM ingredient i JOIN ingredient_v7 v ON v.id = l.ingredient_id
                      WHERE i.name = v.name COLLATE NOCASE)),
            l.amount
        FROM dish_ingredient_v7 l;

        DROP TABLE unit_v7;
        DROP TABLE ingredient_category_v7;
        DROP TABLE dish_category_v7;
        DROP TABLE ingredient_v7;
        DROP TABLE dish_v7;
        DROP TABLE dish_ingredient_v7;
        DROP TABLE missing_v7;
        """;
}
