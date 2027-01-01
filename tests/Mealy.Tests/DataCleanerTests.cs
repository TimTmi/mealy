using mealy.Ingredients;
using mealy.Plans;
using mealy.Repositories;
using mealy.Settings;
using mealy.Shopping;
using Microsoft.Data.Sqlite;
using Xunit;

namespace mealy.Tests;

/// <summary>Clearing against a file in a temporary folder of its own, never the user's data.</summary>
public sealed class DataCleanerTests : IDisposable
{
    private static readonly string[] Shopping = ["shopping_list", "shopping_item", "shopping_extra"];
    private static readonly string[] Plan = ["plan", "meal", "meal_dish"];
    private static readonly string[] Dishes = ["dish", "dish_ingredient"];
    private static readonly string[] Lookups = ["unit", "ingredient_category", "dish_category", "meal_type"];
    private static readonly string[] All = [.. Shopping, .. Plan, .. Dishes, "ingredient", .. Lookups, "settings"];

    private readonly string _folder = Directory.CreateTempSubdirectory("mealy-test-").FullName;
    private readonly Database _db;
    private readonly DataCleaner _cleaner;

    public DataCleanerTests()
    {
        _db = new Database(Path.Combine(_folder, "mealy.db"));
        _cleaner = new DataCleaner(_db);

        // On top of the seeded dishes and ingredients, a row in every table, and defaults the user changed or deleted.
        var units = new UnitRepository(_db);
        var categories = new IngredientCategoryRepository(_db);
        var types = new MealTypeRepository(_db);
        var ingredients = new IngredientRepository(_db, units, categories);
        var dishes = new DishRepository(_db, ingredients, new DishCategoryRepository(_db));
        var plans = new PlanRepository(_db, types, dishes);
        var shopping = new ShoppingRepository(_db, plans, ingredients);

        units.Upsert(new Unit(Guid.NewGuid(), "cup"));
        Execute("DELETE FROM unit WHERE name = 'kg'");
        Execute("UPDATE ingredient_category SET name = 'Veg', color = 'pink', icon = NULL WHERE name = 'Produce'");
        types.Upsert(new MealType(Guid.NewGuid(), "Brunch"));
        types.Move(types.GetAll()[0].Id, 1);
        plans.Upsert(new Plan(
            Guid.NewGuid(), new(2027, 1, 2), [new Meal(Guid.NewGuid(), types.GetAll()[0], [new MealDish(dishes.GetAll()[0])])]));
        shopping.Start(new DateRange(new(2027, 1, 2), new(2027, 1, 8)));
        shopping.AddAmount(ingredients.GetAll()[0].Id, 5);
        shopping.AddExtra("Soap");
        new SettingsRepository(_db).Save(new UserSettings(10, true, true, DayOfWeek.Sunday));

        Assert.All(All, table => Assert.NotEmpty(Rows(_db, table)));
    }

    public void Dispose()
    {
        _db.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_folder, recursive: true);
    }

    public static TheoryData<ClearScope, string[]> Scopes => new()
    {
        { ClearScope.Shopping, Shopping },
        { ClearScope.Plan, [.. Shopping, .. Plan] },
        { ClearScope.Dishes, [.. Shopping, .. Plan, .. Dishes] },
        { ClearScope.Ingredients, [.. Shopping, .. Plan, .. Dishes, "ingredient"] },
    };

    [Theory]
    [MemberData(nameof(Scopes))]
    public void Clear_EmptiesWhatDependsOnIt_KeepingTheRest(ClearScope scope, string[] cleared)
    {
        var before = Snapshot(_db);

        _cleaner.Clear(scope);

        var after = Snapshot(_db);
        Assert.All(cleared, table => Assert.Empty(after[table]));
        Assert.All(All.Except(cleared), table => Assert.Equal(before[table], after[table]));
    }

    [Fact]
    public void ClearAll_BringsBackOnlyTheDefaultLookups_KeepingSettings()
    {
        using var fresh = new Database(":memory:");
        var settings = Rows(_db, "settings");

        _cleaner.Clear(ClearScope.All);
        AssertDefaults();
        _cleaner.Clear(ClearScope.All); // the seeds can run again
        AssertDefaults();

        void AssertDefaults()
        {
            Assert.All([.. Shopping, .. Plan, .. Dishes, "ingredient"], table => Assert.Empty(Rows(_db, table)));
            Assert.All(Lookups, table => Assert.Equal(Rows(fresh, table), Rows(_db, table))); // colours, icons, order
            Assert.Equal(settings, Rows(_db, "settings"));
        }
    }

    [Fact]
    public void Reopening_AfterClearAll_DoesNotBringDishesOrIngredientsBack()
    {
        _cleaner.Clear(ClearScope.All);

        using var reopened = new Database(Path.Combine(_folder, "mealy.db"));

        Assert.Empty(Rows(reopened, "dish"));
        Assert.Empty(Rows(reopened, "ingredient"));
    }

    [Theory]
    [InlineData("BEFORE DELETE ON ingredient")] // after shopping, plan and dishes went
    [InlineData("BEFORE INSERT ON meal_type")] // while the defaults come back
    public void Clear_ThatFailsHalfway_ChangesNothing(string when)
    {
        var before = Snapshot(_db);
        Execute($"CREATE TRIGGER fail {when} BEGIN SELECT RAISE(ABORT, 'no'); END");

        Assert.Throws<SqliteException>(() => _cleaner.Clear(ClearScope.All));

        Assert.Equal(before, Snapshot(_db));
        Execute("DROP TRIGGER fail");
        _cleaner.Clear(ClearScope.All); // and it can be tried again
        Assert.Empty(Rows(_db, "ingredient"));
    }

    [Fact]
    public void Replace_WithACopy_MakesTheOtherDatabaseTheSame()
    {
        Execute("UPDATE dish SET name = 'Phở \"bò\" \\ 🍜' WHERE rowid = 1");
        using var other = new Database(Path.Combine(_folder, "other.db"));

        new DataCleaner(other).Replace($"\n{_cleaner.CopyAsText()}\n");

        Assert.Equal(Snapshot(_db), Snapshot(other));
        Assert.Equal(_cleaner.CopyAsText(), new DataCleaner(other).CopyAsText()); // row order too
    }

    [Fact]
    public void Replace_WithTextThatIsNoCopy_ChangesNothing()
    {
        var before = Snapshot(_db);
        var copy = _cleaner.CopyAsText();
        var version = $"\"mealy\":{Database.SchemaVersion}";

        Assert.All(
            ["", "milk, eggs", "[]", "{}", copy[..^1], copy[..(copy.Length / 2)], copy.Replace(version, "\"mealy\":1")],
            text => Assert.Throws<FormatException>(() => _cleaner.Replace(text)));

        Assert.Equal(before, Snapshot(_db));
    }

    [Theory]
    [InlineData("\"dish\":", "\"dishes\":")] // a table missing
    [InlineData("\"is_favorite\":", "\"favorite\":")] // a column missing
    [InlineData("\"week_start\":0", "\"week_start\":9")] // a value the database refuses
    [InlineData("\"week_start\":0", "\"week_start\":[]")]
    [InlineData("\"unit\":[", "\"unit\":[],\"old\":[")] // rows that refer to missing ones, found on commit
    [InlineData("\"settings\":[", "\"settings\":[],\"old\":[")]
    public void Replace_WithDamagedData_ChangesNothing(string text, string damaged)
    {
        var before = Snapshot(_db);
        var copy = _cleaner.CopyAsText();
        Assert.Contains(text, copy);

        Assert.Throws<FormatException>(() => _cleaner.Replace(copy.Replace(text, damaged)));

        Assert.Equal(before, Snapshot(_db));
        _cleaner.Replace(copy); // and it can be tried again
        Assert.Equal(before, Snapshot(_db));
    }

    private static Dictionary<string, List<string>> Snapshot(Database db) => All.ToDictionary(t => t, t => Rows(db, t));

    // Every row as text, every column included.
    private static List<string> Rows(Database db, string table)
    {
        using var command = db.Connection.CreateCommand();
        command.CommandText = $"SELECT * FROM {table}";
        using var reader = command.ExecuteReader();
        var rows = new List<string>();
        while (reader.Read())
            rows.Add(string.Join("|", Enumerable.Range(0, reader.FieldCount).Select(i => $"{reader.GetName(i)}={reader.GetValue(i)}")));
        rows.Sort(StringComparer.Ordinal);
        return rows;
    }

    private void Execute(string sql)
    {
        using var command = _db.Connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }
}
