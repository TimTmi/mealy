using mealy.Dishes;
using mealy.Ingredients;
using mealy.Plans;
using mealy.Shopping;
using Xunit;

namespace mealy.Tests;

public sealed class ShoppingWeekTests : RepositoryTestBase
{
    private static readonly DateOnly First = new(2027, 1, 1); // a Friday

    [Fact]
    public void Weeks_CountFromTheFirstDay_AndTheLastMayBeShorter()
    {
        Shopping.Start(new DateRange(First, First.AddDays(15)));

        Assert.Equal(
            [
                new DateRange(First, First.AddDays(6)),
                new DateRange(First.AddDays(7), First.AddDays(13)),
                new DateRange(First.AddDays(14), First.AddDays(15)),
            ],
            Shopping.GetWeeks().Select(w => w.Dates));

        Shopping.SetDates(DateRange.Single(First));
        Assert.Equal(DateRange.Single(First), Assert.Single(Shopping.GetWeeks()).Dates);
        Shopping.SetDates(new DateRange(First, First.AddDays(6)));
        Assert.Single(Shopping.GetWeeks());
    }

    [Fact]
    public void Weeks_AreNoneWithoutAList() => Assert.Empty(Shopping.GetWeeks());

    [Fact]
    public void EachWeek_HasItsOwnPlansAndNeeds_SkippingLeftovers()
    {
        var rice = SaveIngredient("Rice");
        var bowl = SaveDish("Rice bowl", (rice, 100m));
        SavePlan(-1, new MealDish(bowl)); // outside
        SavePlan(0, new MealDish(bowl));
        SavePlan(6, new MealDish(bowl), new MealDish(bowl));
        SavePlan(7, new MealDish(bowl, isLeftover: true));
        SavePlan(13, new MealDish(bowl));
        SavePlan(14, new MealDish(bowl)); // outside
        Shopping.Start(new DateRange(First, First.AddDays(13)));

        var weeks = Shopping.GetWeeks();

        Assert.Equal([First, First.AddDays(6)], weeks[0].Plans.Select(p => p.Date));
        Assert.Equal([First.AddDays(7), First.AddDays(13)], weeks[1].Plans.Select(p => p.Date));
        AssertAmounts(300m, 100m);
    }

    [Theory]
    [InlineData(50, 50, 200, 300)]
    [InlineData(100, 0, 200, 300)]
    [InlineData(250, 0, 50, 300)]
    [InlineData(350, 0, 0, 250)]
    public void Bought_CoversTheFirstWeeksFirst(int bought, int first, int second, int third)
    {
        var rice = StartWithRice(100m, 200m, 300m);
        // The only way to have bought part of it: tick a smaller amount, then go back to the plan's.
        Shopping.SetAmount(rice.Id, bought);
        Shopping.SetBought(rice.Id, true);
        Shopping.SetAmount(rice.Id, 600m);

        AssertAmounts(first, second, third);
    }

    [Theory]
    [InlineData(700, 200, 200, 300)] // raised: the first week
    [InlineData(500, 100, 200, 200)] // lowered: off the last ones
    [InlineData(250, 100, 150, 0)]
    [InlineData(40, 40, 0, 0)]
    public void AnEditedAmount_ChangesTheFirstWeekUp_AndTheLastOnesDown(int amount, int first, int second, int third)
    {
        var rice = StartWithRice(100m, 200m, 300m);
        Shopping.SetAmount(rice.Id, amount);

        AssertAmounts(first, second, third);
    }

    [Fact]
    public void AnEditAndABoughtAmount_WorkTogether()
    {
        var rice = StartWithRice(100m, 200m, 300m);
        Shopping.SetAmount(rice.Id, 150m);
        Shopping.SetBought(rice.Id, true);

        Shopping.SetAmount(rice.Id, 700m); // first week 200
        AssertAmounts(50m, 200m, 300m);
        Shopping.SetAmount(rice.Id, 400m); // last week 100
        AssertAmounts(0m, 150m, 100m);
    }

    [Fact]
    public void ARaisedAmount_GoesToTheFirstWeek_EvenIfOnlyALaterOneNeedsIt()
    {
        var rice = StartWithRice(0m, 0m, 100m);
        Shopping.AddAmount(rice.Id, 30m);
        AssertAmounts(30m, 0m, 100m);
    }

    [Fact]
    public void WhatHasNoDay_GoesToTheFirstWeek()
    {
        StartWithRice(100m, 200m);
        var egg = SaveIngredient("Egg");
        Shopping.AddAmount(egg.Id, 6m);
        Shopping.AddExtra("soap");
        Shopping.AddExtra("foil");
        Shopping.AddExtra("tape");
        var extras = Shopping.Get()!.Extras;
        Shopping.SetExtraBought(extras[1].Id, true);
        Shopping.SetExtraRemoved(extras[2].Id, true);

        var weeks = Shopping.GetWeeks();

        Assert.Equal(["Egg", "Rice"], weeks[0].Items.Select(i => i.Ingredient.Name));
        Assert.Equal(["Rice"], weeks[1].Items.Select(i => i.Ingredient.Name));
        Assert.Equal(["soap"], weeks[0].Extras.Select(e => e.Name));
        Assert.Empty(weeks[1].Extras);
    }

    [Fact]
    public void WhatIsBoughtOrRemoved_IsOnNoWeek_ButThePlanStays()
    {
        var rice = StartWithRice(100m, 200m);
        Shopping.SetBought(rice.Id, true);
        Assert.All(Shopping.GetWeeks(), w => Assert.Empty(w.Items));
        Assert.All(Shopping.GetWeeks(), w => Assert.False(w.IsEmpty));

        Shopping.SetBought(rice.Id, false);
        Shopping.SetRemoved(rice.Id, true);
        Assert.All(Shopping.GetWeeks(), w => Assert.Empty(w.Items));
    }

    [Fact]
    public void AWeek_IsEmptyWithNothingPlannedOrToBuy()
    {
        Shopping.Start(DateRange.Single(First));
        Assert.True(Shopping.GetWeeks()[0].IsEmpty);
        SavePlan(0);
        Assert.True(Shopping.GetWeeks()[0].IsEmpty); // a meal without dishes
        Shopping.AddExtra("soap");
        Assert.False(Shopping.GetWeeks()[0].IsEmpty);
    }

    [Fact]
    public void Weeks_AlwaysAddUpToWhatTheListStillNeeds()
    {
        var random = new Random(7);
        for (var round = 0; round < 500; round++)
        {
            var ingredients = Enumerable.Range(0, 4)
                .Select(i => new Ingredient(Guid.NewGuid(), $"Ingredient {i}", Gram, Produce)).ToList();
            var dates = new DateRange(First, First.AddDays(random.Next(30)));
            var plans = Enumerable.Range(0, dates.To.DayNumber - First.DayNumber + 1)
                .Where(_ => random.Next(3) > 0)
                .Select(day => Plan(day, ingredients
                    .Where(_ => random.Next(2) == 0)
                    .Select(i => new MealDish(
                        new Dish(Guid.NewGuid(), "Dish", [new IngredientAmount(i, Amount())], Main),
                        random.Next(4) == 0))
                    .ToArray()))
                .ToList();
            var planned = PlanNeeds.Of(plans);
            var items = ingredients.Select(i =>
            {
                var need = planned.TryGetValue(i.Id, out var p) ? p.Amount : 0;
                var edit = random.Next(2) == 0 ? null : new ShoppingEdit(Amount(), random.Next(5) == 0, need);
                return new ShoppingItem(i, need, random.Next(2) == 0 ? 0 : Amount(), edit);
            }).ToList();

            var weeks = ShoppingWeek.Split(new ShoppingList(dates, items, [], true), plans);

            Assert.Equal(plans, weeks.SelectMany(w => w.Plans));
            Assert.All(weeks.SelectMany(w => w.Items), i => Assert.True(i.Amount > 0));
            foreach (var item in items)
                Assert.Equal(
                    item.IsRemoved ? 0 : item.Remaining,
                    weeks.Sum(w => w.Items.Where(i => i.Ingredient == item.Ingredient).Sum(i => i.Amount)));
        }

        decimal Amount() => random.Next(1, 5000) / 10m;
    }

    // What is left of the only ingredient in each week, which has to be what the list says is left.
    private void AssertAmounts(params decimal[] expected)
    {
        Assert.Equal(expected, Shopping.GetWeeks().Select(w => w.Items.SingleOrDefault()?.Amount ?? 0));
        Assert.Equal(Assert.Single(Shopping.Get()!.Items).Remaining, expected.Sum());
    }

    // A list of whole weeks, each with a dish that needs this much rice on its third day, if any.
    private Ingredient StartWithRice(params decimal[] amounts)
    {
        var rice = SaveIngredient("Rice");
        for (var i = 0; i < amounts.Length; i++)
            if (amounts[i] > 0)
                SavePlan(i * 7 + 2, new MealDish(SaveDish($"Rice bowl {i}", (rice, amounts[i]))));
        Shopping.Start(new DateRange(First, First.AddDays(amounts.Length * 7 - 1)));
        return rice;
    }

    private void SavePlan(int day, params MealDish[] dishes) => Plans.Upsert(Plan(day, dishes));

    private static Plan Plan(int day, params MealDish[] dishes) =>
        new(Guid.NewGuid(), First.AddDays(day), [new Meal(Guid.NewGuid(), Dinner, dishes)]);
}
