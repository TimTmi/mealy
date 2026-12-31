using System;
using Godot;
using mealy.Dishes;
using mealy.Ingredients;
using mealy.Plans;
using mealy.Repositories;

namespace mealy;

public partial class App : Control
{
    private const string DatabasePath = "user://mealy.db";
    private const string BackupFolder = "user://backups";

    private Database? _database;

    public IRepository<Unit> Units { get; private set; } = null!;
    public IRepository<IngredientCategory> IngredientCategories { get; private set; } = null!;
    public IRepository<DishCategory> DishCategories { get; private set; } = null!;
    public IOrderedRepository<MealType> MealTypes { get; private set; } = null!;
    public IRepository<Ingredient> Ingredients { get; private set; } = null!;
    public DishRepository Dishes { get; private set; } = null!;
    public PlanRepository Plans { get; private set; } = null!;
    public ShoppingRepository Shopping { get; private set; } = null!;
    public SettingsRepository Settings { get; private set; } = null!;
    public DataCleaner Cleaner { get; private set; } = null!;

    public override void _EnterTree()
    {
        GetWindow().ContentScaleFactor = DisplayServer.ScreenGetScale();

        try
        {
            _database = new Database(ProjectSettings.GlobalizePath(DatabasePath));
        }
        catch (Exception e)
        {
            GD.PushError($"Could not open database {DatabasePath}: {e}");
            GetTree().Quit(1);
            return;
        }

        var units = new UnitRepository(_database);
        var ingredientCategories = new IngredientCategoryRepository(_database);
        var dishCategories = new DishCategoryRepository(_database);
        var mealTypes = new MealTypeRepository(_database);
        var ingredients = new IngredientRepository(_database, units, ingredientCategories);
        var dishes = new DishRepository(_database, ingredients, dishCategories);

        Units = units;
        IngredientCategories = ingredientCategories;
        DishCategories = dishCategories;
        MealTypes = mealTypes;
        Ingredients = ingredients;
        Dishes = dishes;
        Plans = new PlanRepository(_database, mealTypes, dishes);
        Shopping = new ShoppingRepository(_database, Plans, ingredients);
        Settings = new SettingsRepository(_database);
        Cleaner = new DataCleaner(_database, ProjectSettings.GlobalizePath(BackupFolder));
    }

    public override void _ExitTree()
    {
        _database?.Dispose();
        _database = null;
    }
}
