using mealy.Dishes;
using mealy.Ingredients;
using mealy.Plans;
using mealy.Repositories;
using Xunit;

namespace mealy.Tests;

public sealed class LookupRepositoryTests : RepositoryTestBase
{
    [Fact]
    public void GetAll_ReturnsSeededRows_OrderedByName()
    {
        Assert.Equal(["g", "kg", "l", "ml", "pcs", "tbsp", "tsp"], Units.GetAll().Select(u => u.Name));
        Assert.Equal(4, MealTypes.GetAll().Count);
        Assert.Equal(6, DishCategories.GetAll().Count);
        Assert.Equal(7, IngredientCategories.GetAll().Count);
    }

    [Fact]
    public void Upsert_InsertsThenRenames()
    {
        var cup = new Unit(Guid.NewGuid(), "cup");
        Units.Upsert(cup);
        Assert.Equal("cup", Units.GetById(cup.Id)?.Name);

        Units.Upsert(new Unit(cup.Id, "cups"));
        Assert.Equal("cups", Units.GetById(cup.Id)?.Name);
        Assert.Equal(8, Units.GetAll().Count);
    }

    [Fact]
    public void GetById_Missing_ReturnsNull() => Assert.Null(Units.GetById(Guid.NewGuid()));

    [Fact]
    public void Upsert_DuplicateNameIgnoringCase_Throws() =>
        Assert.Throws<DuplicateEntityException>(() => Units.Upsert(new Unit(Guid.NewGuid(), "KG")));

    [Fact]
    public void Delete_Unused_Removes()
    {
        Units.Delete(Gram.Id);
        Assert.Null(Units.GetById(Gram.Id));
    }

    [Fact]
    public void Delete_InUse_ThrowsAndKeepsRow()
    {
        SaveIngredient("Tomato");

        Assert.Throws<EntityInUseException>(() => Units.Delete(Gram.Id));
        Assert.NotNull(Units.GetById(Gram.Id));
    }

    [Fact]
    public void StyledLookups_RoundTripColourAndIcon()
    {
        var soups = new DishCategory(Guid.NewGuid(), "Stews", "teal", "CookingPot");
        DishCategories.Upsert(soups);
        var loaded = DishCategories.GetById(soups.Id)!;
        Assert.Equal(("Stews", "teal", "CookingPot"), (loaded.Name, loaded.Color, loaded.Icon));

        DishCategories.Upsert(new DishCategory(soups.Id, "Stews"));
        loaded = DishCategories.GetById(soups.Id)!;
        Assert.Equal(((string?)null, (string?)null), (loaded.Color, loaded.Icon));

        MealTypes.Upsert(new MealType(Breakfast.Id, "Breakfast", "orange", null));
        var breakfast = MealTypes.GetAll().Single(m => m.Id == Breakfast.Id);
        Assert.Equal(("orange", (string?)null), (breakfast.Color, breakfast.Icon));
    }

    [Fact]
    public void SeededStyles_ReachReferencingEntities()
    {
        var tomato = SaveIngredient("Tomato");
        var category = Ingredients.GetById(tomato.Id)!.Category;
        Assert.Equal(("green", "Carrot"), (category.Color, category.Icon));

        IngredientCategories.Upsert(new IngredientCategory(Produce.Id, "Produce", "blue", "LeafyGreen"));
        category = Ingredients.GetById(tomato.Id)!.Category;
        Assert.Equal(("blue", "LeafyGreen"), (category.Color, category.Icon));
    }

    [Fact]
    public void MealTypes_ComeInTheirOrder_NewOnesLast_SavingKeepsThePlace()
    {
        Assert.Equal(["Breakfast", "Lunch", "Dinner", "Snack"], MealTypes.GetAll().Select(m => m.Name));

        var brunch = new MealType(Guid.NewGuid(), "Brunch");
        MealTypes.Upsert(brunch);
        MealTypes.Upsert(new MealType(Breakfast.Id, "Early", "orange", null));

        Assert.Equal(["Early", "Lunch", "Dinner", "Snack", "Brunch"], MealTypes.GetAll().Select(m => m.Name));
    }

    [Fact]
    public void MealTypes_Move_StopsAtTheEnds_AndIgnoresMissingIds()
    {
        MealTypes.Move(Dinner.Id, -1);
        Assert.Equal(["Breakfast", "Dinner", "Lunch", "Snack"], MealTypes.GetAll().Select(m => m.Name));

        MealTypes.Move(Dinner.Id, -5);
        MealTypes.Move(Breakfast.Id, 9);
        MealTypes.Move(Guid.NewGuid(), 1);
        Assert.Equal(["Dinner", "Lunch", "Snack", "Breakfast"], MealTypes.GetAll().Select(m => m.Name));

        // Renumbered from 0, so the next new one still goes last.
        MealTypes.Upsert(new MealType(Guid.NewGuid(), "Brunch"));
        Assert.Equal("Brunch", MealTypes.GetAll()[^1].Name);
    }
}
