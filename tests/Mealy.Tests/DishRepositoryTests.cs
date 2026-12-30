using System.Globalization;
using mealy.Dishes;
using mealy.Plans;
using mealy.Repositories;
using Microsoft.Data.Sqlite;
using Xunit;

namespace mealy.Tests;

public sealed class DishRepositoryTests : RepositoryTestBase
{
    [Fact]
    public void Upsert_RoundTripsIngredientsInOrder_WithExactAmounts()
    {
        var tomato = SaveIngredient("Tomato");
        var basil = SaveIngredient("Basil");
        var dish = SaveDish("Salad", (tomato, 250.125m), (basil, 0.1m), (tomato, 3m));

        var loaded = Dishes.GetById(dish.Id)!;
        Assert.Equal(("Salad", Main.Id), (loaded.Name, loaded.Category.Id));
        Assert.Equal(
            [(tomato.Id, 250.125m), (basil.Id, 0.1m), (tomato.Id, 3m)],
            loaded.Ingredients.Select(i => (i.Ingredient.Id, i.Amount)));
        Assert.Equal("g", loaded.Ingredients[0].Ingredient.Unit.Name);
    }

    [Fact]
    public void Upsert_DuplicateNameIgnoringCase_Throws()
    {
        SaveDish("Salad");

        Assert.Throws<DuplicateEntityException>(() => SaveDish("SALAD"));
    }

    [Fact]
    public void Upsert_RenamingOnlyCase_Succeeds()
    {
        var dish = SaveDish("salad");

        Dishes.Upsert(new Dish(dish.Id, "Salad", [], Main));

        Assert.Equal("Salad", Dishes.GetById(dish.Id)!.Name);
    }

    [Fact]
    public void Amounts_RoundTrip_UnderCommaDecimalCulture()
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("vi-VN");
        try
        {
            var dish = SaveDish("Soup", (SaveIngredient("Salt"), 1.5m));
            Assert.Equal(1.5m, Dishes.GetById(dish.Id)!.Ingredients[0].Amount);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Upsert_Existing_ReplacesIngredients()
    {
        var tomato = SaveIngredient("Tomato");
        var basil = SaveIngredient("Basil");
        var dish = SaveDish("Salad", (tomato, 1m), (basil, 2m));

        Dishes.Upsert(new Dish(dish.Id, "Basil salad", [new IngredientAmount(basil, 5m)], Main));

        var loaded = Assert.Single(Dishes.GetAll());
        Assert.Equal("Basil salad", loaded.Name);
        Assert.Equal([(basil.Id, 5m)], loaded.Ingredients.Select(i => (i.Ingredient.Id, i.Amount)));
    }

    [Fact]
    public void Upsert_Failing_RollsBackWholeDish()
    {
        var tomato = SaveIngredient("Tomato");
        var dish = SaveDish("Salad", (tomato, 1m));
        var unsaved = new mealy.Ingredients.Ingredient(Guid.NewGuid(), "Ghost", Gram, Produce);

        Assert.Throws<SqliteException>(() =>
            Dishes.Upsert(new Dish(dish.Id, "Renamed", [new IngredientAmount(unsaved, 1m)], Main)));

        var loaded = Dishes.GetById(dish.Id)!;
        Assert.Equal("Salad", loaded.Name);
        Assert.Equal([tomato.Id], loaded.Ingredients.Select(i => i.Ingredient.Id));
    }

    [Fact]
    public void Delete_RemovesOwnedIngredientAmounts()
    {
        var dish = SaveDish("Salad", (SaveIngredient("Tomato"), 1m));

        Dishes.Delete(dish.Id);

        Assert.Null(Dishes.GetById(dish.Id));
        Assert.Equal(0, Count("dish_ingredient"));
    }

    [Fact]
    public void Delete_UsedByPlan_Throws()
    {
        var dish = SaveDish("Salad");
        Plans.Upsert(new mealy.Plans.Plan(
            Guid.NewGuid(), new DateOnly(2026, 11, 18), [new mealy.Plans.Meal(Guid.NewGuid(), Dinner, [new mealy.Plans.MealDish(dish)])]));

        Assert.Throws<EntityInUseException>(() => Dishes.Delete(dish.Id));
    }

    [Fact]
    public void Upsert_RoundTripsFavourite()
    {
        var dish = SaveDish("Salad");
        Assert.False(Dishes.GetById(dish.Id)!.IsFavorite);

        Dishes.Upsert(new Dish(dish.Id, dish.Name, dish.Ingredients, Main, isFavorite: true));
        Assert.True(Dishes.GetById(dish.Id)!.IsFavorite);

        Dishes.Upsert(new Dish(dish.Id, dish.Name, dish.Ingredients, Main));
        Assert.False(Dishes.GetById(dish.Id)!.IsFavorite);
    }

    [Fact]
    public void SetFavorite_ChangesOnlyTheFlag()
    {
        var dish = SaveDish("Salad", (SaveIngredient("Basil"), 5m));

        Dishes.SetFavorite(dish.Id, true);

        var loaded = Dishes.GetById(dish.Id)!;
        Assert.True(loaded.IsFavorite);
        Assert.Equal(("Salad", 1), (loaded.Name, loaded.Ingredients.Count));
    }

    [Fact]
    public void LastEaten_IsLatestPlanOnOrBeforeTheDay_LeftoversIncluded()
    {
        var soup = SaveDish("Soup");
        var salad = SaveDish("Salad");
        var stew = SaveDish("Stew");
        var day = new DateOnly(2026, 12, 30);
        SavePlan(day.AddDays(-5), new MealDish(soup), new MealDish(salad));
        SavePlan(day.AddDays(-2), new MealDish(soup, isLeftover: true));
        SavePlan(day.AddDays(1), new MealDish(salad), new MealDish(stew));

        var lastEaten = Dishes.LastEaten(day);

        Assert.Equal(day.AddDays(-2), lastEaten[soup.Id]);
        Assert.Equal(day.AddDays(-5), lastEaten[salad.Id]);
        Assert.False(lastEaten.ContainsKey(stew.Id));
    }

    private void SavePlan(DateOnly date, params MealDish[] dishes) =>
        Plans.Upsert(new Plan(Guid.NewGuid(), date, [new Meal(Guid.NewGuid(), Dinner, dishes)]));
}
