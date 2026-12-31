using mealy.Repositories;
using mealy.Settings;
using Microsoft.Data.Sqlite;
using Xunit;

namespace mealy.Tests;

public sealed class DatabaseTests : IDisposable
{
    private const string GramId = "ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c";
    private const string ProduceId = "b9b283b7-6eea-4bc4-bf61-bd722cc41a74";
    private const string MainId = "69fea21d-7a2e-472c-8b36-f92c3e0633e5";

    // Back to before v12: no settings.
    private const string UndoV12 = """
        DROP TABLE settings;
        """;

    // Back to before v11: also no list, only what was bought per day.
    private const string UndoV11 = UndoV12 + """
        DROP TABLE shopping_extra;
        DROP TABLE shopping_item;
        DROP TABLE shopping_list;
        CREATE TABLE shopping_bought (
            date          TEXT NOT NULL CHECK (date IS strftime('%Y-%m-%d', date)),
            ingredient_id TEXT NOT NULL REFERENCES ingredient (id) ON DELETE CASCADE,
            amount        TEXT NOT NULL,
            PRIMARY KEY (date, ingredient_id)
        ) STRICT;
        CREATE INDEX ix_shopping_bought_ingredient_id ON shopping_bought (ingredient_id);
        """;

    // Back to before v10: also nothing records what was bought.
    private const string UndoV10 = UndoV11 + """
        DROP TABLE shopping_bought;
        """;

    // Back to before v9: also dishes can't be favourites.
    private const string UndoV9 = UndoV10 + """
        ALTER TABLE dish DROP COLUMN is_favorite;
        """;

    // Back to before v8: also meal types have no order.
    private const string UndoV8 = UndoV9 + """
        ALTER TABLE meal_type DROP COLUMN position;
        """;

    // Back to before v7: also no seeded dishes (their ingredient lines cascade), nor the ingredients v7 added.
    private const string UndoV7 = UndoV8 + """
        DELETE FROM dish;
        DELETE FROM ingredient WHERE name IN
            ('Lettuce', 'Cucumber', 'Lemon', 'Banana', 'Cocoa powder', 'Honey', 'Frozen berries', 'Ice cream');
        """;

    // Back to before v6: also dish names not unique.
    private const string UndoV6 = UndoV7 + """
        DROP INDEX ux_dish_name;
        """;

    // Back to before v5: also no colour or icon on categories and meal types. Older migration tests start with it.
    private const string UndoV5 = UndoV6 + """
        ALTER TABLE ingredient_category DROP COLUMN color;
        ALTER TABLE ingredient_category DROP COLUMN icon;
        ALTER TABLE dish_category DROP COLUMN color;
        ALTER TABLE dish_category DROP COLUMN icon;
        ALTER TABLE meal_type DROP COLUMN color;
        ALTER TABLE meal_type DROP COLUMN icon;
        """;

    private readonly string _path = Path.Combine(Path.GetTempPath(), $"mealy-test-{Guid.NewGuid()}.db");

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        File.Delete(_path);
    }

    [Fact]
    public void NewDatabase_IsAtCurrentVersion_WithSeededLookupsAndIngredients()
    {
        using var db = new Database(":memory:");

        Assert.Equal(Database.SchemaVersion, Scalar<long>(db, "PRAGMA user_version"));
        Assert.Equal(7, Scalar<long>(db, "SELECT count(*) FROM unit"));
        Assert.Equal(7, Scalar<long>(db, "SELECT count(*) FROM ingredient_category"));
        Assert.Equal(6, Scalar<long>(db, "SELECT count(*) FROM dish_category"));
        Assert.Equal(4, Scalar<long>(db, "SELECT count(*) FROM meal_type"));
        Assert.Equal("g", Scalar<string>(db, $"SELECT name FROM unit WHERE id = '{GramId}'"));
        Assert.Equal(33, Scalar<long>(db, "SELECT count(*) FROM ingredient")); // 25 from v4, 8 more from v7
        Assert.Equal(23, Scalar<long>(db, "SELECT count(*) FROM dish"));
        Assert.Equal(116, Scalar<long>(db, "SELECT count(*) FROM dish_ingredient"));
        Assert.Equal(3, Scalar<long>(db, "SELECT min(n) FROM (SELECT count(i.id) AS n FROM ingredient_category c LEFT JOIN ingredient i ON i.category_id = c.id GROUP BY c.id)"));
        Assert.Equal(3, Scalar<long>(db, "SELECT min(n) FROM (SELECT count(d.id) AS n FROM dish_category c LEFT JOIN dish d ON d.category_id = c.id GROUP BY c.id)"));
    }

    [Fact]
    public void Reopening_DoesNotReseed_SoUserDeletionsStick()
    {
        using (var db = new Database(_path))
        {
            Execute(db, "DELETE FROM unit WHERE name = 'kg'"); // a unit no seeded ingredient uses
        }

        using var reopened = new Database(_path);
        Assert.Equal(6, Scalar<long>(reopened, "SELECT count(*) FROM unit"));
    }

    [Fact]
    public void Opening_NewerSchemaVersion_Throws()
    {
        using (var db = new Database(_path))
        {
            Execute(db, $"PRAGMA user_version = {Database.SchemaVersion + 1}");
        }

        Assert.Throws<InvalidOperationException>(() => new Database(_path));
    }

    [Fact]
    public void OpeningV1Database_AddsLeftoverFlag_KeepingRows()
    {
        var mealId = Guid.NewGuid();
        var dishId = Guid.NewGuid();
        using (var db = new Database(_path))
        {
            // Back to the v1 shape: meal_dish without is_leftover, ingredient names not unique.
            Execute(db, UndoV5);
            Execute(db, $"""
                DROP INDEX ux_ingredient_name;
                ALTER TABLE meal_dish DROP COLUMN is_leftover;
                PRAGMA user_version = 1;
                INSERT INTO dish (id, name, category_id) VALUES ('{dishId}', 'Salad', '{MainId}');
                INSERT INTO plan VALUES ('{Guid.NewGuid()}', '2026-11-18');
                INSERT INTO meal SELECT '{mealId}', id, 0, '641bdf6d-06cf-49a9-8f21-a39b03fe860b' FROM plan;
                INSERT INTO meal_dish VALUES ('{mealId}', 0, '{dishId}');
                """);
        }

        using var migrated = new Database(_path);
        Assert.Equal(Database.SchemaVersion, Scalar<long>(migrated, "PRAGMA user_version"));
        Assert.Equal(0, Scalar<long>(migrated, $"SELECT is_leftover FROM meal_dish WHERE meal_id = '{mealId}'"));
        Assert.Throws<SqliteException>(() => Execute(migrated, "UPDATE meal_dish SET is_leftover = 2"));
    }

    [Fact]
    public void OpeningV2Database_MakesIngredientNamesUnique_RenamingDuplicates()
    {
        using (var db = new Database(_path))
        {
            // Back to the v2 shape: no seeded ingredients, names not unique, with clashes ignoring case.
            Execute(db, UndoV5);
            Execute(db, "DELETE FROM ingredient; DROP INDEX ux_ingredient_name; PRAGMA user_version = 2;");
            foreach (var name in new[] { "Salt", "salt", "Salt (2)", "Pepper", "SALT" })
                Execute(db, $"INSERT INTO ingredient VALUES ('{Guid.NewGuid()}', '{name}', '{GramId}', '{ProduceId}')");
        }

        using var migrated = new Database(_path);
        Assert.Equal(Database.SchemaVersion, Scalar<long>(migrated, "PRAGMA user_version"));
        Assert.Equal(
            ["Salt", "salt (3)", "Salt (2)", "Pepper", "SALT (4)"],
            Names(migrated, "SELECT name FROM ingredient ORDER BY rowid LIMIT 5")); // the v4 seed follows
        Assert.Throws<SqliteException>(() =>
            Execute(migrated, $"INSERT INTO ingredient VALUES ('{Guid.NewGuid()}', 'PEPPER', '{GramId}', '{ProduceId}')"));
    }

    [Fact]
    public void OpeningV3Database_SeedsIngredients_SkippingTakenNamesAndMissingLookups()
    {
        var saltId = Guid.NewGuid();
        using (var db = new Database(_path))
        {
            // Back to v3: no seeded ingredients, the user deleted tbsp and added their own "salt".
            Execute(db, UndoV5);
            Execute(db, $"""
                DELETE FROM ingredient;
                DELETE FROM unit WHERE name = 'tbsp';
                INSERT INTO ingredient VALUES ('{saltId}', 'salt', '{GramId}', '{ProduceId}');
                PRAGMA user_version = 3;
                """);
        }

        using var migrated = new Database(_path);
        Assert.Equal(Database.SchemaVersion, Scalar<long>(migrated, "PRAGMA user_version"));
        // v4 skips Salt (name taken) and Soy sauce (tbsp gone); v7 then adds Soy sauce and tbsp back for its dishes.
        Assert.Equal(33, Scalar<long>(migrated, "SELECT count(*) FROM ingredient")); // and adds 8 of its own
        Assert.Equal(saltId.ToString(), Scalar<string>(migrated, "SELECT id FROM ingredient WHERE name = 'Salt' COLLATE NOCASE"));
        Assert.Equal(1, Scalar<long>(migrated, "SELECT count(*) FROM unit WHERE name = 'tbsp'"));
    }

    [Fact]
    public void OpeningV4Database_StylesSeededLookupsById_LeavingOthersPlain()
    {
        var ownId = Guid.NewGuid();
        using (var db = new Database(_path))
        {
            // Back to v4; the user renamed Produce, deleted Frozen and added a category of their own.
            Execute(db, UndoV5);
            Execute(db, $"""
                UPDATE ingredient_category SET name = 'Veg' WHERE id = '{ProduceId}';
                DELETE FROM ingredient WHERE category_id IN (SELECT id FROM ingredient_category WHERE name = 'Frozen');
                DELETE FROM ingredient_category WHERE name = 'Frozen';
                INSERT INTO ingredient_category VALUES ('{ownId}', 'Baby food');
                PRAGMA user_version = 4;
                """);
        }

        using var migrated = new Database(_path);
        Assert.Equal(Database.SchemaVersion, Scalar<long>(migrated, "PRAGMA user_version"));
        Assert.Equal(
            ["green", "Carrot"],
            Names(migrated, $"SELECT color FROM ingredient_category WHERE id = '{ProduceId}' UNION ALL SELECT icon FROM ingredient_category WHERE id = '{ProduceId}'"));
        Assert.Equal(1, Scalar<long>(migrated, $"SELECT color IS NULL AND icon IS NULL FROM ingredient_category WHERE id = '{ownId}'"));
        Assert.Equal(8, Scalar<long>(migrated, "SELECT count(*) FROM ingredient_category")); // v7 adds Frozen back for Frozen peas
        Assert.Equal(0, Scalar<long>(migrated, "SELECT count(*) FROM dish_category WHERE color IS NULL OR icon IS NULL"));
        Assert.Equal(0, Scalar<long>(migrated, "SELECT count(*) FROM meal_type WHERE color IS NULL OR icon IS NULL"));
        Assert.Equal(0, Scalar<long>(migrated, "SELECT count(*) FROM temp.sqlite_master WHERE name = 'style_v5'"));
    }

    [Fact]
    public void OpeningV5Database_MakesDishNamesUnique_RenamingDuplicates()
    {
        using (var db = new Database(_path))
        {
            // Back to v5, with dish names that clash ignoring case.
            Execute(db, UndoV6);
            Execute(db, "PRAGMA user_version = 5;");
            foreach (var name in new[] { "Pho", "pho", "Pho (2)", "Curry", "PHO" })
                Execute(db, $"INSERT INTO dish (id, name, category_id) VALUES ('{Guid.NewGuid()}', '{name}', '{MainId}')");
        }

        using var migrated = new Database(_path);
        Assert.Equal(Database.SchemaVersion, Scalar<long>(migrated, "PRAGMA user_version"));
        Assert.Equal(
            ["Pho", "pho (3)", "Pho (2)", "Curry", "PHO (4)"],
            Names(migrated, "SELECT name FROM dish ORDER BY rowid LIMIT 5")); // the v7 seed follows
        Assert.Throws<SqliteException>(() =>
            Execute(migrated, $"INSERT INTO dish (id, name, category_id) VALUES ('{Guid.NewGuid()}', 'CURRY', '{MainId}')"));
    }

    [Fact]
    public void OpeningV6Database_SeedsDishes_AddingBackWhatTheyNeed()
    {
        var omeletteId = Guid.NewGuid();
        var saltId = Guid.NewGuid();
        using (var db = new Database(_path))
        {
            // Back to v6. The user added their own "omelette", replaced Salt with their own "salt", and deleted
            // Bacon, Soy sauce with its unit tbsp, and the Soup category.
            Execute(db, UndoV7);
            Execute(db, $"""
                INSERT INTO dish (id, name, category_id) VALUES ('{omeletteId}', 'omelette', '{MainId}');
                DELETE FROM ingredient WHERE name IN ('Salt', 'Bacon', 'Soy sauce');
                INSERT INTO ingredient VALUES ('{saltId}', 'salt', '{GramId}', '{ProduceId}');
                DELETE FROM unit WHERE name = 'tbsp';
                DELETE FROM dish_category WHERE name = 'Soup';
                PRAGMA user_version = 6;
                """);
        }

        using var migrated = new Database(_path);
        Assert.Equal(Database.SchemaVersion, Scalar<long>(migrated, "PRAGMA user_version"));
        Assert.Equal(23, Scalar<long>(migrated, "SELECT count(*) FROM dish")); // 22 seeded + the user's omelette
        Assert.Equal(0, Scalar<long>(migrated, $"SELECT count(*) FROM dish_ingredient WHERE dish_id = '{omeletteId}'"));
        Assert.Equal(110, Scalar<long>(migrated, "SELECT count(*) FROM dish_ingredient")); // 116 - Omelette's 6

        // Found by name: the user's salt, not a second one.
        Assert.Equal(1, Scalar<long>(migrated, "SELECT count(*) FROM ingredient WHERE name = 'Salt' COLLATE NOCASE"));
        Assert.Equal(0, Scalar<long>(migrated, $"""
            SELECT count(*) FROM dish_ingredient
            WHERE ingredient_id IN (SELECT id FROM ingredient WHERE name = 'Salt' COLLATE NOCASE) AND ingredient_id <> '{saltId}'
            """));

        // Added back as seeded: Bacon, Soy sauce and its unit, the Soup category with its style.
        Assert.Equal(
            ["Bacon", "Eggs", "Bread"],
            Names(migrated, """
                SELECT i.name FROM dish_ingredient di JOIN dish d ON d.id = di.dish_id
                JOIN ingredient i ON i.id = di.ingredient_id WHERE d.name = 'Bacon and eggs' ORDER BY di.position
                """));
        Assert.Equal("tbsp", Scalar<string>(migrated, "SELECT u.name FROM ingredient i JOIN unit u ON u.id = i.unit_id WHERE i.name = 'Soy sauce'"));
        Assert.Equal(
            ["Soup", "yellow", "Soup"],
            Names(migrated, "SELECT c.name FROM dish_category c WHERE name = 'Soup' UNION ALL SELECT color FROM dish_category WHERE name = 'Soup' UNION ALL SELECT icon FROM dish_category WHERE name = 'Soup'"));
        Assert.Equal(3, Scalar<long>(migrated, "SELECT count(*) FROM dish d JOIN dish_category c ON c.id = d.category_id WHERE c.name = 'Soup'"));
        Assert.Equal(0, Scalar<long>(migrated, "SELECT count(*) FROM temp.sqlite_master WHERE name LIKE '%_v7'"));
    }

    [Fact]
    public void ForeignKeys_AreEnforced()
    {
        using var db = new Database(":memory:");

        Assert.Equal(1, Scalar<long>(db, "PRAGMA foreign_keys"));
        var ex = Assert.Throws<SqliteException>(() =>
            InsertIngredient(db, Guid.NewGuid(), unitId: Guid.NewGuid().ToString()));
        Assert.Contains("FOREIGN KEY", ex.Message);
    }

    [Fact]
    public void DeletingReferencedLookup_IsRestricted()
    {
        using var db = new Database(":memory:");
        InsertIngredient(db, Guid.NewGuid(), GramId);

        var ex = Assert.Throws<SqliteException>(() => Execute(db, $"DELETE FROM unit WHERE id = '{GramId}'"));
        Assert.Contains("FOREIGN KEY", ex.Message);
    }

    [Fact]
    public void DeletingOwner_CascadesToOwnedChildren()
    {
        using var db = new Database(":memory:");
        var ingredientId = Guid.NewGuid();
        var dishId = Guid.NewGuid();
        var planId = Guid.NewGuid();
        var mealId = Guid.NewGuid();
        InsertIngredient(db, ingredientId, GramId);
        Execute(db, $"""
            INSERT INTO dish (id, name, category_id) VALUES ('{dishId}', 'Salad', '{MainId}');
            INSERT INTO dish_ingredient VALUES ('{dishId}', 0, '{ingredientId}', '150.5');
            INSERT INTO plan VALUES ('{planId}', '2026-11-18');
            INSERT INTO meal VALUES ('{mealId}', '{planId}', 0, '641bdf6d-06cf-49a9-8f21-a39b03fe860b');
            INSERT INTO meal_dish (meal_id, position, dish_id) VALUES ('{mealId}', 0, '{dishId}');
            """);

        Assert.Throws<SqliteException>(() => Execute(db, $"DELETE FROM dish WHERE id = '{dishId}'"));

        Execute(db, $"DELETE FROM plan WHERE id = '{planId}'");
        Assert.Equal(0, Scalar<long>(db, "SELECT count(*) FROM meal"));
        Assert.Equal(0, Scalar<long>(db, "SELECT count(*) FROM meal_dish"));

        Execute(db, $"DELETE FROM dish WHERE id = '{dishId}'");
        Assert.Equal(0, Scalar<long>(db, $"SELECT count(*) FROM dish_ingredient WHERE dish_id = '{dishId}'"));
    }

    [Fact]
    public void RawGuidParameter_IsRejected()
    {
        using var db = new Database(":memory:");
        using var command = db.Connection.CreateCommand();
        command.CommandText = "INSERT INTO unit (id, name) VALUES ($id, 'cup')";
        command.Parameters.AddWithValue("$id", Guid.NewGuid()); // library binds uppercase TEXT

        Assert.Throws<SqliteException>(() => command.ExecuteNonQuery());

        command.Parameters["$id"].Value = Guid.NewGuid().ToString();
        command.ExecuteNonQuery();
    }

    [Fact]
    public void LookupNames_AreUniqueIgnoringCase()
    {
        using var db = new Database(":memory:");

        Assert.Throws<SqliteException>(() =>
            Execute(db, $"INSERT INTO unit VALUES ('{Guid.NewGuid()}', 'G')"));
    }

    [Fact]
    public void PlanDate_MustBeIsoDate()
    {
        using var db = new Database(":memory:");

        Assert.Throws<SqliteException>(() =>
            Execute(db, $"INSERT INTO plan VALUES ('{Guid.NewGuid()}', '18/11/2026')"));
    }

    [Fact]
    public void PlanDate_IsUnique()
    {
        using var db = new Database(":memory:");
        Execute(db, $"INSERT INTO plan VALUES ('{Guid.NewGuid()}', '2026-11-18')");

        Assert.Throws<SqliteException>(() =>
            Execute(db, $"INSERT INTO plan VALUES ('{Guid.NewGuid()}', '2026-11-18')"));
    }

    [Fact]
    public void OpeningV7Database_OrdersMealTypes_SeededInEatingOrderThenTheUsersByName()
    {
        using (var db = new Database(_path))
        {
            // Back to v7. The user renamed Lunch, deleted Snack and added two of their own.
            Execute(db, UndoV8);
            Execute(db, $"""
                UPDATE meal_type SET name = 'Midday' WHERE name = 'Lunch';
                DELETE FROM meal_type WHERE name = 'Snack';
                INSERT INTO meal_type (id, name) VALUES ('{Guid.NewGuid()}', 'Supper'), ('{Guid.NewGuid()}', 'Brunch');
                PRAGMA user_version = 7;
                """);
        }

        using var migrated = new Database(_path);
        Assert.Equal(Database.SchemaVersion, Scalar<long>(migrated, "PRAGMA user_version"));
        Assert.Equal(
            ["Breakfast", "Midday", "Dinner", "Brunch", "Supper"],
            Names(migrated, "SELECT name FROM meal_type ORDER BY position"));
        Assert.Equal(4, Scalar<long>(migrated, "SELECT max(position) FROM meal_type"));
    }

    [Fact]
    public void OpeningV8Database_KeepsDishes_NoneFavourite()
    {
        int dishes;
        using (var db = new Database(_path))
        {
            Execute(db, UndoV9 + "PRAGMA user_version = 8;");
            dishes = (int)Scalar<long>(db, "SELECT count(*) FROM dish");
        }

        using var migrated = new Database(_path);
        Assert.Equal(Database.SchemaVersion, Scalar<long>(migrated, "PRAGMA user_version"));
        Assert.Equal(dishes, Scalar<long>(migrated, "SELECT count(*) FROM dish WHERE is_favorite = 0"));
        Assert.True(dishes > 0);
    }

    [Fact]
    public void OpeningV9Database_AddsShoppingTables_WithoutAList()
    {
        using (var db = new Database(_path))
            Execute(db, UndoV10 + "PRAGMA user_version = 9;");

        using var migrated = new Database(_path);
        Assert.Equal(Database.SchemaVersion, Scalar<long>(migrated, "PRAGMA user_version"));
        Assert.Equal(0, Scalar<long>(migrated, "SELECT count(*) FROM shopping_list"));
    }

    [Fact]
    public void OpeningV10Database_DropsTicksPerDay_KeepingPlansDishesAndIngredients()
    {
        // Every row of what must survive, as text.
        const string kept = """
            SELECT 'plan ' || id || date FROM plan
            UNION ALL SELECT 'meal ' || id || plan_id || position || meal_type_id FROM meal
            UNION ALL SELECT 'meal_dish ' || meal_id || position || dish_id || is_leftover FROM meal_dish
            UNION ALL SELECT 'dish ' || id || name || category_id || is_favorite FROM dish
            UNION ALL SELECT 'line ' || dish_id || position || ingredient_id || amount FROM dish_ingredient
            UNION ALL SELECT 'ingredient ' || id || name || unit_id || category_id FROM ingredient
            ORDER BY 1
            """;
        List<string> before;
        using (var db = new Database(_path))
        {
            var (plan, meal) = (Guid.NewGuid(), Guid.NewGuid());
            Execute(db, UndoV11 + $"""
                PRAGMA user_version = 10;
                INSERT INTO plan VALUES ('{plan}', '2027-01-01');
                INSERT INTO meal SELECT '{meal}', '{plan}', 0, id FROM meal_type LIMIT 1;
                INSERT INTO meal_dish (meal_id, position, dish_id) SELECT '{meal}', 0, id FROM dish LIMIT 1;
                INSERT INTO shopping_bought SELECT '2027-01-01', id, '5' FROM ingredient;
                """);
            before = Names(db, kept);
        }

        using var migrated = new Database(_path);
        Assert.Equal(Database.SchemaVersion, Scalar<long>(migrated, "PRAGMA user_version"));
        Assert.Equal(before, Names(migrated, kept));
        Assert.Contains(before, row => row.StartsWith("meal_dish "));
        Assert.Equal(0, Scalar<long>(migrated, "SELECT count(*) FROM sqlite_master WHERE name = 'shopping_bought'"));
        Assert.Equal(0, Scalar<long>(migrated, "SELECT count(*) FROM shopping_item"));
    }

    [Fact]
    public void OpeningV11Database_AddsDefaultSettings_KeepingTheShoppingList()
    {
        using (var db = new Database(_path))
        {
            Execute(db, UndoV12 + """
                PRAGMA user_version = 11;
                INSERT INTO shopping_list VALUES (1, '2027-01-02', '2027-01-08');
                INSERT INTO shopping_extra (id, position, name) VALUES ('ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c', 0, 'Soap');
                """);
        }

        using var migrated = new Database(_path);
        Assert.Equal(Database.SchemaVersion, Scalar<long>(migrated, "PRAGMA user_version"));
        Assert.Equal(
            new UserSettings(7, ShopsWholePlan: false, IncludesToday: false, DayOfWeek.Monday),
            new SettingsRepository(migrated).Get());
        Assert.Equal(
            ["2027-01-02", "2027-01-08", "Soap"],
            Names(migrated, "SELECT from_date FROM shopping_list UNION ALL SELECT to_date FROM shopping_list UNION ALL SELECT name FROM shopping_extra"));
        Assert.Equal(33, Scalar<long>(migrated, "SELECT count(*) FROM ingredient"));
        Assert.Equal(23, Scalar<long>(migrated, "SELECT count(*) FROM dish"));
    }

    private static void InsertIngredient(Database db, Guid id, string unitId) =>
        Execute(db, $"INSERT INTO ingredient VALUES ('{id}', 'Basil', '{unitId}', '{ProduceId}')");

    private static void Execute(Database db, string sql)
    {
        using var command = db.Connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static List<string> Names(Database db, string sql)
    {
        using var command = db.Connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var names = new List<string>();
        while (reader.Read())
            names.Add(reader.GetString(0));
        return names;
    }

    private static T Scalar<T>(Database db, string sql)
    {
        using var command = db.Connection.CreateCommand();
        command.CommandText = sql;
        return (T)command.ExecuteScalar()!;
    }
}
