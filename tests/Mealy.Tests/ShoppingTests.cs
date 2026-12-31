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
    public void Get_IsNullBeforeTheFirstList()
    {
        Assert.Null(Shopping.Get());
        Shopping.Start(NextWeek);
        var list = Current();
        Assert.Equal(NextWeek, list.Dates);
        Assert.Empty(list.Items);
        Assert.False(list.HasChanges);
    }

    [Fact]
    public void Items_SumEveryOccurrenceInItsDates_SkippingLeftovers()
    {
        var rice = SaveIngredient("Rice");
        var egg = SaveIngredient("Egg");
        var friedRice = SaveDish("Fried rice", (rice, 200m), (egg, 2m));
        var omelette = SaveDish("Omelette", (egg, 0.5m));
        SavePlan(0, new MealDish(friedRice)); // today: outside
        SavePlan(1, new MealDish(friedRice), new MealDish(friedRice), new MealDish(omelette));
        SavePlan(7, new MealDish(friedRice), new MealDish(omelette, isLeftover: true));
        SavePlan(8, new MealDish(omelette)); // outside
        Shopping.Start(NextWeek);

        Assert.Equal([("Egg", 6.5m), ("Rice", 600m)],
            Current().Items.Select(i => (i.Ingredient.Name, i.Remaining)));
    }

    [Fact]
    public void Bought_AfterThePlanChanges_LeavesOnlyTheExtra()
    {
        var rice = StartWithRice(100m, day: 2);
        Shopping.SetBought(rice.Id, true);
        Assert.True(Item().IsBought);

        SavePlan(4, new MealDish(Dishes.GetAll().Single()));
        Assert.Equal((200m, 100m), (Item().Needed, Item().Remaining));

        Shopping.SetBought(rice.Id, true);
        Assert.Equal((200m, 200m), (Item().Needed, Item().Bought));

        Shopping.SetBought(rice.Id, false);
        Assert.Equal(200m, Item().Remaining);
        Assert.False(Current().HasChanges); // nothing of it stays behind
    }

    [Fact]
    public void SetDates_KeepsTicksEditsAndExtras_AlsoWhileTheDatesDontShowThem()
    {
        var rice = StartWithRice(100m, day: 2);
        var egg = SaveIngredient("Egg");
        Shopping.SetBought(rice.Id, true);
        Shopping.AddAmount(egg.Id, 6m);
        Shopping.AddExtra("soap");

        Shopping.SetDates(DateRange.Single(Today.AddDays(5))); // needs no rice
        Assert.Equal(["Egg"], Current().Items.Select(i => i.Ingredient.Name));
        Assert.Single(Current().Extras);
        Assert.True(Current().HasChanges);

        Shopping.SetDates(NextWeek);
        Assert.True(Item("Rice").IsBought);
    }

    [Fact]
    public void Start_ClearsTicksEditsAndExtras()
    {
        var rice = StartWithRice(100m, day: 2);
        Shopping.SetBought(rice.Id, true);
        Shopping.SetAmount(rice.Id, 300m);
        Shopping.AddExtra("soap");

        Shopping.Start(NextWeek);

        Assert.Equal((100m, 0m, null), (Item().Needed, Item().Bought, Item().Edit));
        Assert.Empty(Current().Extras);
        Assert.False(Current().HasChanges);
    }

    [Fact]
    public void SetAmount_ReplacesThePlansAmount_AndRemembersItSoALaterChangeShows()
    {
        var rice = StartWithRice(200m, day: 2);
        Shopping.SetAmount(rice.Id, 300m);
        Assert.Equal((300m, 200m), (Item().Needed, Item().Planned));
        Assert.Equal("plan: 200 g", ShoppingText.PlanNote(Item()));

        SavePlan(3, new MealDish(Dishes.GetAll().Single()));
        Assert.Equal(300m, Item().Needed);
        Assert.Equal("plan: 400 g, was 200 g", ShoppingText.PlanNote(Item()));

        Shopping.SetAmount(rice.Id, 300m); // the same again: seen
        Assert.Equal("plan: 400 g", ShoppingText.PlanNote(Item()));

        Shopping.SetAmount(rice.Id, 400m); // the plan's own amount: no edit
        Assert.Null(Item().Edit);
        Assert.Equal("", ShoppingText.PlanNote(Item()));
    }

    [Fact]
    public void AnEditedAmount_StaysWhenThePlanNoLongerNeedsIt()
    {
        var rice = StartWithRice(200m, day: 2);
        Shopping.SetAmount(rice.Id, 300m);

        Plans.Delete(Plans.GetAll().Single().Id);

        Assert.Equal(300m, Item().Needed);
        Assert.Equal("plan: none, was 200 g", ShoppingText.PlanNote(Item()));
    }

    [Fact]
    public void AddAmount_RaisesWhatIsNeeded_KeepingWhatWasBought()
    {
        var rice = StartWithRice(200m, day: 2);
        Shopping.SetBought(rice.Id, true);

        Shopping.AddAmount(rice.Id, 100m);

        Assert.Equal((300m, 200m, 100m), (Item().Needed, Item().Bought, Item().Remaining));
    }

    [Fact]
    public void AddAmount_PutsAnIngredientThePlanDoesntNeedOnTheList()
    {
        Shopping.Start(NextWeek);
        var egg = SaveIngredient("Egg");

        Shopping.AddAmount(egg.Id, 6m);
        Assert.Equal((6m, 0m), (Item().Needed, Item().Planned));
        Assert.Equal("added", ShoppingText.PlanNote(Item()));

        Shopping.AddAmount(egg.Id, 4m);
        Assert.Equal(10m, Item().Needed);
    }

    [Fact]
    public void AddAmount_StartsFromNothing_ForWhatWasRemovedOrIsNotShown()
    {
        var rice = StartWithRice(200m, day: 2);
        Shopping.SetBought(rice.Id, true);
        Shopping.SetRemoved(rice.Id, true);
        Shopping.AddAmount(rice.Id, 100m);
        Assert.Equal((100m, 100m, false), (Item().Needed, Item().Remaining, Item().IsRemoved));

        Shopping.Start(NextWeek);
        Shopping.SetBought(rice.Id, true);
        Shopping.SetDates(DateRange.Single(Today.AddDays(5)));
        Shopping.AddAmount(rice.Id, 100m);
        Assert.Equal((100m, 100m), (Item().Needed, Item().Remaining));
    }

    [Fact]
    public void Removed_StaysOnTheList_AndComesBackAsItWas()
    {
        var rice = StartWithRice(200m, day: 2);
        Shopping.SetRemoved(rice.Id, true);
        Assert.True(Item().IsRemoved);
        Assert.Equal("", ShoppingText.Format(Current()));
        Shopping.SetRemoved(rice.Id, false);
        Assert.Null(Item().Edit);

        Shopping.SetAmount(rice.Id, 300m);
        Shopping.SetRemoved(rice.Id, true);
        Assert.Equal((true, 300m), (Item().IsRemoved, Item().Needed));
        Shopping.SetRemoved(rice.Id, false);
        Assert.Equal((false, 300m), (Item().IsRemoved, Item().Needed));
    }

    [Fact]
    public void Extras_AreTickedRemovedAndRestored_InTheOrderAdded()
    {
        Shopping.Start(NextWeek);
        Shopping.AddExtra("soap");
        Shopping.AddExtra("foil");
        var soap = Current().Extras[0];

        Shopping.SetExtraBought(soap.Id, true);
        Shopping.SetExtraRemoved(soap.Id, true);
        Assert.Equal([("soap", true, true), ("foil", false, false)],
            Current().Extras.Select(e => (e.Name, e.IsBought, e.IsRemoved)));

        Shopping.AddExtra("Soap"); // again: the same one, back on the list
        Assert.Equal([("soap", false, false), ("foil", false, false)],
            Current().Extras.Select(e => (e.Name, e.IsBought, e.IsRemoved)));
    }

    [Fact]
    public void DeletingAnIngredient_DropsItFromTheList()
    {
        Shopping.Start(NextWeek);
        var egg = SaveIngredient("Egg");
        Shopping.AddAmount(egg.Id, 6m);

        Ingredients.Delete(egg.Id);

        Assert.Empty(Current().Items);
        Assert.Equal(0, Count("shopping_item"));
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
    public void Text_ListsWhatIsLeftByCategory_ThenTheExtras()
    {
        var frozen = new IngredientCategory(Guid.NewGuid(), "Frozen");
        ShoppingItem Item(string name, IngredientCategory category, decimal planned, decimal bought = 0,
            ShoppingEdit? edit = null) =>
            new(new Ingredient(Guid.NewGuid(), name, Gram, category), planned, bought, edit);
        ShoppingExtra Extra(string name, bool isBought = false, bool isRemoved = false) =>
            new(Guid.NewGuid(), name, isBought, isRemoved);

        Assert.Equal("Frozen\n- Peas: 150 g\n\nProduce\n- Carrot: 50.5 g\n\nOther\n- soap",
            ShoppingText.Format(new ShoppingList(
                NextWeek,
                [
                    Item("Peas", frozen, 100m, edit: new ShoppingEdit(150m, false, 100m)),
                    Item("Carrot", Produce, 100.5m, 50m),
                    Item("Leek", Produce, 100m, edit: new ShoppingEdit(null, true, 100m)),
                    Item("Onion", Produce, 100m, 100m),
                ],
                [Extra("soap"), Extra("foil", isBought: true), Extra("tape", isRemoved: true)],
                true)));
    }

    [Fact]
    public void IngredientSearch_PutsTheLikeliestFirst()
    {
        var all = new[] { "Brown rice", "Rice noodles", "Egg", "Rice", "Rice flour" }
            .Select(name => new Ingredient(Guid.NewGuid(), name, Gram, Produce)).ToList();
        string[] Find(string text) =>
            IngredientSearch.Find(all, text).Select(i => i.Name).ToArray();

        Assert.Equal(["Rice", "Rice flour", "Rice noodles", "Brown rice"], Find(" rice "));
        Assert.Equal("Rice", Find("RI")[0]);
        Assert.Empty(Find("soap"));
        Assert.Equal(all.Select(i => i.Name), Find("  "));
    }

    private ShoppingList Current() => Shopping.Get()!;

    private ShoppingItem Item() => Assert.Single(Current().Items);

    private ShoppingItem Item(string name) => Current().Items.Single(i => i.Ingredient.Name == name);

    // A list for the next 7 days, with one dish that needs this much rice planned on one of them.
    private Ingredient StartWithRice(decimal amount, int day)
    {
        var rice = SaveIngredient("Rice");
        SavePlan(day, new MealDish(SaveDish("Rice bowl", (rice, amount))));
        Shopping.Start(NextWeek);
        return rice;
    }

    private Plan SavePlan(int daysFromToday, params MealDish[] dishes)
    {
        var plan = new Plan(Guid.NewGuid(), Today.AddDays(daysFromToday), [new Meal(Guid.NewGuid(), Dinner, dishes)]);
        Plans.Upsert(plan);
        return plan;
    }
}
