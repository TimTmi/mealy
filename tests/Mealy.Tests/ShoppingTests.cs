using mealy.Dishes;
using mealy.Ingredients;
using mealy.Plans;
using mealy.Shopping;
using mealy.Ui;
using Xunit;

namespace mealy.Tests;

public sealed class ShoppingTests : RepositoryTestBase
{
    private static readonly DateOnly Today = new(2026, 12, 31); // a Thursday
    private static readonly DateRange NextWeek = DateRange.NextDays(Today, 7);

    [Fact]
    public void Ranges_StartTomorrow_UnlessTodayIsIncluded()
    {
        Assert.Equal(new DateRange(new(2027, 1, 1), new(2027, 1, 7)), NextWeek);
        Assert.True(DateRange.Until(Today, Today).IsEmpty);
        // Including today adds it; the last day stays.
        Assert.Equal(new DateRange(Today, new(2027, 1, 7)), DateRange.NextDays(Today, 7, includeToday: true));
        Assert.Equal(DateRange.Single(Today), DateRange.Until(Today, Today, includeToday: true));
        Assert.Equal(new DateRange(Today, new(2027, 1, 3)), DateRange.RestOfWeek(Today, new(2026, 12, 28)));
        Assert.Equal(new DateRange(new(2027, 1, 4), new(2027, 1, 10)), DateRange.RestOfWeek(Today, new(2027, 1, 4)));
        Assert.True(DateRange.RestOfWeek(Today, new(2026, 12, 21)).IsEmpty);
    }

    [Fact]
    public void StartingOn_MovesTheLastDayOnlyWhenItWouldComeFirst()
    {
        Assert.Equal(new DateRange(new(2027, 1, 5), new(2027, 1, 7)), NextWeek.StartingOn(new(2027, 1, 5)));
        Assert.Equal(DateRange.Single(new(2027, 1, 7)), NextWeek.StartingOn(new(2027, 1, 7)));
        Assert.Equal(DateRange.Single(new(2027, 1, 9)), NextWeek.StartingOn(new(2027, 1, 9)));
        Assert.Equal(new DateRange(Today, new(2027, 1, 7)), NextWeek.StartingOn(Today));
    }

    [Fact]
    public void UpcomingOrNextWeek_DropsDaysGoneBy()
    {
        Assert.Equal(NextWeek, default(DateRange).UpcomingOrNextWeek(Today)); // nothing picked yet
        Assert.Equal(NextWeek, new DateRange(new(2026, 12, 20), new(2026, 12, 30)).UpcomingOrNextWeek(Today));
        Assert.Equal(DateRange.Single(Today), new DateRange(new(2026, 12, 20), Today).UpcomingOrNextWeek(Today));
        Assert.Equal(DateRange.Single(Today), DateRange.Single(Today).UpcomingOrNextWeek(Today));
        Assert.Equal(NextWeek, NextWeek.UpcomingOrNextWeek(Today));
    }

    [Fact]
    public void GetItems_SumsEveryOccurrenceInRange_SkippingLeftovers()
    {
        var rice = SaveIngredient("Rice");
        var egg = SaveIngredient("Egg");
        var friedRice = SaveDish("Fried rice", (rice, 200m), (egg, 2m));
        var omelette = SaveDish("Omelette", (egg, 0.5m));
        SavePlan(0, new MealDish(friedRice)); // today: outside
        SavePlan(1, new MealDish(friedRice), new MealDish(friedRice), new MealDish(omelette));
        SavePlan(7, new MealDish(friedRice), new MealDish(omelette, isLeftover: true));
        SavePlan(8, new MealDish(omelette)); // outside

        Assert.Equal([("Egg", 6.5m), ("Rice", 600m)],
            Shopping.GetItems(NextWeek).Select(i => (i.Ingredient.Name, i.Remaining)));
    }

    [Fact]
    public void SetBought_CarriesOverToOverlappingRanges()
    {
        var rice = SaveIngredient("Rice");
        var dish = SaveDish("Rice bowl", (rice, 100m));
        SavePlan(2, new MealDish(dish));
        SavePlan(8, new MealDish(dish));

        Shopping.SetBought(NextWeek, rice.Id, true);

        Assert.True(Item(NextWeek).IsBought);
        var tomorrow = Item(DateRange.NextDays(Today.AddDays(1), 7)); // now also covers day 8
        Assert.Equal((200m, 100m), (tomorrow.Needed, tomorrow.Remaining));

        Shopping.SetBought(NextWeek, rice.Id, false);
        Assert.Equal(100m, Item(NextWeek).Remaining);
        Assert.Equal(0, Count("shopping_bought"));
    }

    [Fact]
    public void Bought_AfterThePlanChanges_LeavesOnlyTheExtra()
    {
        var rice = SaveIngredient("Rice");
        var dish = SaveDish("Rice bowl", (rice, 100m));
        var plan = SavePlan(2, new MealDish(dish));
        Shopping.SetBought(NextWeek, rice.Id, true);

        Plans.Delete(plan.Id);
        SavePlan(3, new MealDish(dish)); // moved to another day of the range
        Assert.True(Item(NextWeek).IsBought);

        SavePlan(4, new MealDish(dish));
        Assert.Equal(100m, Item(NextWeek).Remaining);

        Shopping.SetBought(NextWeek, rice.Id, true);
        Assert.Equal((200m, 200m), (Item(NextWeek).Needed, Item(NextWeek).Bought));
    }

    [Fact]
    public void DeletingAnIngredient_DropsWhatWasBought()
    {
        var rice = SaveIngredient("Rice");
        var dish = SaveDish("Rice bowl", (rice, 100m));
        var plan = SavePlan(1, new MealDish(dish));
        Shopping.SetBought(NextWeek, rice.Id, true);
        Plans.Delete(plan.Id);
        Dishes.Delete(dish.Id);

        Ingredients.Delete(rice.Id);

        Assert.Equal(0, Count("shopping_bought"));
    }

    [Fact]
    public void LastDate_IsTheLatestPlan()
    {
        Assert.Null(Plans.LastDate());
        SavePlan(9);
        SavePlan(3);
        Assert.Equal(Today.AddDays(9), Plans.LastDate());
    }

    [Fact]
    public void Text_ListsWhatIsLeftByCategory()
    {
        var frozen = new IngredientCategory(Guid.NewGuid(), "Frozen");
        ShoppingItem Item(string name, IngredientCategory category, decimal needed, decimal bought) =>
            new(new Ingredient(Guid.NewGuid(), name, Gram, category), needed, bought);

        Assert.Equal("Frozen\n- Peas: 150 g\n\nProduce\n- Carrot: 50.5 g", ShoppingText.Format([
            Item("Peas", frozen, 150m, 0m),
            Item("Carrot", Produce, 100.5m, 50m),
            Item("Onion", Produce, 100m, 100m),
        ]));
    }

    private ShoppingItem Item(DateRange range) => Assert.Single(Shopping.GetItems(range));

    private Plan SavePlan(int daysFromToday, params MealDish[] dishes)
    {
        var plan = new Plan(Guid.NewGuid(), Today.AddDays(daysFromToday), [new Meal(Guid.NewGuid(), Dinner, dishes)]);
        Plans.Upsert(plan);
        return plan;
    }
}
