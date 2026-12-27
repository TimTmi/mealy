using mealy.Ingredients;
using mealy.Repositories;
using Xunit;

namespace mealy.Tests;

public sealed class IngredientRepositoryTests : RepositoryTestBase
{
    [Fact]
    public void Upsert_RoundTripsWithHydratedReferences()
    {
        var tomato = SaveIngredient("Tomato");

        var loaded = Ingredients.GetById(tomato.Id)!;
        Assert.Equal("Tomato", loaded.Name);
        Assert.Equal((Gram.Id, "g"), (loaded.Unit.Id, loaded.Unit.Name));
        Assert.Equal((Produce.Id, "Produce"), (loaded.Category.Id, loaded.Category.Name));
    }

    [Fact]
    public void Upsert_Existing_Updates()
    {
        var tomato = SaveIngredient("Tomato");
        var pieces = Units.GetAll().Single(u => u.Name == "pcs");

        Ingredients.Upsert(new Ingredient(tomato.Id, "Cherry tomato", pieces, Produce));

        var loaded = Assert.Single(Ingredients.GetAll());
        Assert.Equal(("Cherry tomato", pieces.Id), (loaded.Name, loaded.Unit.Id));
    }

    [Fact]
    public void GetAll_OrdersByNameIgnoringCase()
    {
        SaveIngredient("onion");
        SaveIngredient("Basil");
        SaveIngredient("Carrot");

        Assert.Equal(["Basil", "Carrot", "onion"], Ingredients.GetAll().Select(i => i.Name));
    }

    [Fact]
    public void Upsert_DuplicateNameIgnoringCase_Throws()
    {
        SaveIngredient("Tomato");

        Assert.Throws<DuplicateEntityException>(() => SaveIngredient("TOMATO"));
    }

    [Fact]
    public void Delete_UsedByDish_Throws()
    {
        var tomato = SaveIngredient("Tomato");
        SaveDish("Salad", (tomato, 2m));

        Assert.Throws<EntityInUseException>(() => Ingredients.Delete(tomato.Id));
    }
}
