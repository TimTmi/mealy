using mealy.Dishes;
using mealy.Ingredients;
using mealy.Plans;
using mealy.Repositories;

namespace mealy.Tests;

/// <summary>
/// Fresh in-memory database per test, with every repository wired the way the app will. Seeded lookups stay;
/// seeded dishes and ingredients are removed so tests control which ingredients exist and which lookups are in use.
/// </summary>
public abstract class RepositoryTestBase : IDisposable
{
    protected static readonly Unit Gram = new(Guid.Parse("ca6e3fab-7b6b-431a-99cf-c64db3fe5b0c"), "g");
    protected static readonly IngredientCategory Produce =
        new(Guid.Parse("b9b283b7-6eea-4bc4-bf61-bd722cc41a74"), "Produce");
    protected static readonly DishCategory Main = new(Guid.Parse("69fea21d-7a2e-472c-8b36-f92c3e0633e5"), "Main");
    protected static readonly MealType Breakfast = new(Guid.Parse("641bdf6d-06cf-49a9-8f21-a39b03fe860b"), "Breakfast");
    protected static readonly MealType Dinner = new(Guid.Parse("dc04bd9f-f805-48b0-bcf8-c478bf9478c7"), "Dinner");

    protected readonly Database Db = new(":memory:");
    protected readonly UnitRepository Units;
    protected readonly IngredientCategoryRepository IngredientCategories;
    protected readonly DishCategoryRepository DishCategories;
    protected readonly MealTypeRepository MealTypes;
    protected readonly IngredientRepository Ingredients;
    protected readonly DishRepository Dishes;
    protected readonly PlanRepository Plans;
    protected readonly ShoppingRepository Shopping;

    protected RepositoryTestBase()
    {
        Units = new UnitRepository(Db);
        IngredientCategories = new IngredientCategoryRepository(Db);
        DishCategories = new DishCategoryRepository(Db);
        MealTypes = new MealTypeRepository(Db);
        Ingredients = new IngredientRepository(Db, Units, IngredientCategories);
        Dishes = new DishRepository(Db, Ingredients, DishCategories);
        Plans = new PlanRepository(Db, MealTypes, Dishes);
        Shopping = new ShoppingRepository(Db, Plans, Ingredients);

        using var command = Db.Connection.CreateCommand();
        command.CommandText = "DELETE FROM dish; DELETE FROM ingredient";
        command.ExecuteNonQuery();
    }

    public void Dispose() => Db.Dispose();

    protected Ingredient SaveIngredient(string name)
    {
        var ingredient = new Ingredient(Guid.NewGuid(), name, Gram, Produce);
        Ingredients.Upsert(ingredient);
        return ingredient;
    }

    protected Dish SaveDish(string name, params (Ingredient Ingredient, decimal Amount)[] items)
    {
        var dish = new Dish(
            Guid.NewGuid(), name, items.Select(i => new IngredientAmount(i.Ingredient, i.Amount)).ToList(), Main);
        Dishes.Upsert(dish);
        return dish;
    }

    protected long Count(string table)
    {
        using var command = Db.Connection.CreateCommand();
        command.CommandText = $"SELECT count(*) FROM {table}";
        return (long)command.ExecuteScalar()!;
    }
}
