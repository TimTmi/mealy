using mealy.Ingredients;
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
}
