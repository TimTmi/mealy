using mealy.Plans;
using mealy.Repositories;
using Xunit;

namespace mealy.Tests;

public sealed class PlanRepositoryTests : RepositoryTestBase
{
    private static readonly DateOnly Today = new(2026, 11, 18);

    [Fact]
    public void Upsert_RoundTripsMealsAndDishesInOrder()
    {
        var tomato = SaveIngredient("Tomato");
        var salad = SaveDish("Salad", (tomato, 2m));
        var soup = SaveDish("Soup", (tomato, 4m));
        var plan = new Plan(Guid.NewGuid(), Today, [
            new Meal(Guid.NewGuid(), Dinner, [new MealDish(soup), new MealDish(salad)]),
            new Meal(Guid.NewGuid(), Breakfast, [new MealDish(salad, isLeftover: true)]),
        ]);

        Plans.Upsert(plan);

        var loaded = Plans.GetById(plan.Id)!;
        Assert.Equal(Today, loaded.Date);
        Assert.Equal(plan.Meals.Select(m => m.Id), loaded.Meals.Select(m => m.Id));
        Assert.Equal(["Dinner", "Breakfast"], loaded.Meals.Select(m => m.Type.Name));
        Assert.Equal(["Soup", "Salad"], loaded.Meals[0].Dishes.Select(d => d.Dish.Name));
        Assert.Equal(4m, loaded.Meals[0].Dishes[0].Dish.Ingredients[0].Amount);
        Assert.Equal([false, false], loaded.Meals[0].Dishes.Select(d => d.IsLeftover));
        var leftover = Assert.Single(loaded.Meals[1].Dishes);
        Assert.Equal(("Salad", true), (leftover.Dish.Name, leftover.IsLeftover));
    }

    [Fact]
    public void Upsert_Existing_ReplacesMeals()
    {
        var salad = SaveDish("Salad");
        var plan = new Plan(Guid.NewGuid(), Today, [new Meal(Guid.NewGuid(), Dinner, [new MealDish(salad)])]);
        Plans.Upsert(plan);
        var lunch = new Meal(Guid.NewGuid(), Breakfast, [new MealDish(salad), new MealDish(salad)]);

        Plans.Upsert(new Plan(plan.Id, Today.AddDays(1), [lunch]));

        var loaded = Assert.Single(Plans.GetAll());
        Assert.Equal(Today.AddDays(1), loaded.Date);
        Assert.Equal([lunch.Id], loaded.Meals.Select(m => m.Id));
        Assert.Equal(2, loaded.Meals[0].Dishes.Count);
        Assert.Equal(1, Count("meal"));
        Assert.Equal(2, Count("meal_dish"));
    }

    // The day editor re-saves a day with the meals it loaded, keeping their ids, as dishes are added,
    // marked leftover or removed.
    [Fact]
    public void Upsert_Existing_KeepingMealIds_SavesTheEditedDishes()
    {
        var salad = SaveDish("Salad");
        var soup = SaveDish("Soup");
        var dinner = new Meal(Guid.NewGuid(), Dinner, [new MealDish(soup), new MealDish(salad)]);
        var plan = new Plan(Guid.NewGuid(), Today, [dinner]);
        Plans.Upsert(plan);

        var edited = new Meal(dinner.Id, Dinner, [new MealDish(soup, isLeftover: true), new MealDish(soup)]);
        Plans.Upsert(new Plan(plan.Id, Today, [edited]));

        var meal = Assert.Single(Plans.GetById(plan.Id)!.Meals);
        Assert.Equal(dinner.Id, meal.Id);
        Assert.Equal([("Soup", true), ("Soup", false)], meal.Dishes.Select(d => (d.Dish.Name, d.IsLeftover)));
        Assert.Equal(2, Count("meal_dish"));
    }

    [Fact]
    public void Upsert_SecondPlanForSameDate_Throws()
    {
        Plans.Upsert(new Plan(Guid.NewGuid(), Today, []));

        Assert.Throws<DuplicateEntityException>(() => Plans.Upsert(new Plan(Guid.NewGuid(), Today, [])));
        Assert.Single(Plans.GetAll());
    }

    [Fact]
    public void GetAll_OrdersByDate()
    {
        Plans.Upsert(new Plan(Guid.NewGuid(), Today.AddDays(1), []));
        Plans.Upsert(new Plan(Guid.NewGuid(), Today.AddDays(-30), []));
        Plans.Upsert(new Plan(Guid.NewGuid(), Today, []));

        Assert.Equal([Today.AddDays(-30), Today, Today.AddDays(1)], Plans.GetAll().Select(p => p.Date));
    }

    [Fact]
    public void Delete_RemovesOwnedMeals()
    {
        var plan = new Plan(Guid.NewGuid(), Today, [new Meal(Guid.NewGuid(), Dinner, [new MealDish(SaveDish("Salad"))])]);
        Plans.Upsert(plan);

        Plans.Delete(plan.Id);

        Assert.Null(Plans.GetById(plan.Id));
        Assert.Equal(0, Count("meal"));
        Assert.Equal(0, Count("meal_dish"));
    }
}
