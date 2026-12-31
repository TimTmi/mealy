using mealy.Dishes;
using mealy.Ingredients;
using mealy.Pdf;
using mealy.Plans;
using mealy.Shopping;
using PdfSharp.Pdf.IO;
using Xunit;

namespace mealy.Tests;

public sealed class ShoppingPdfTests
{
    private static readonly DateOnly First = new(2027, 1, 1);
    private static readonly Unit Gram = new(Guid.NewGuid(), "g");
    private static readonly DishCategory Main = new(Guid.NewGuid(), "Main");
    private static readonly MealType Lunch = new(Guid.NewGuid(), "Bữa trưa");
    private static readonly MealType Dinner = new(Guid.NewGuid(), "Dinner");

    [Fact]
    public void FileName_SaysTheDates()
    {
        Assert.Equal("Mealy 2027-01-01 to 2027-01-07.pdf", ShoppingPdf.FileName(new(First, First.AddDays(6))));
        Assert.Equal("Mealy 2027-01-01.pdf", ShoppingPdf.FileName(DateRange.Single(First)));
    }

    [Fact]
    public void EachWeek_IsAnA4Page()
    {
        var pdf = Create("week", Week(0, dishes: 2, items: 30), Week(1, dishes: 0, items: 5), Week(2, dishes: 1, items: 0));
        Assert.Equal(3, pdf.PageCount);
        Assert.All(pdf.Pages.Cast<PdfSharp.Pdf.PdfPage>(), p => Assert.Equal((595, 842), ((int)p.Width.Point, (int)p.Height.Point)));
    }

    [Fact]
    public void AFullerWeek_StaysOnOnePage_InSmallerText() =>
        Assert.Equal(1, Create("full", Week(0, dishes: 5, items: 70)).PageCount);

    [Fact]
    public void AWeekThatIsTooFull_GoesOn() =>
        Assert.InRange(Create("overfull", Week(0, dishes: 5, items: 400), Week(1, dishes: 1, items: 3)).PageCount, 3, 6);

    [Fact]
    public void OddText_IsLaidOutToo()
    {
        var endless = new string('W', 5000);
        var week = new ShoppingWeek(
            DateRange.Single(First),
            [Plan(0, [endless, "Pho\u031B\u0309 bo\u0300", "寿司 🍣"], Dinner)],
            [Item(endless, "Produce", 0.123456789m), Item("Gạo", new string('x', 300), 100000000000000000000m)],
            [new ShoppingExtra(Guid.NewGuid(), endless, false, false)]);
        Assert.True(Create("odd", week).PageCount > 1);
    }

    // With MEALY_PDF_DIR set, the files stay there to be looked at.
    private static PdfSharp.Pdf.PdfDocument Create(string name, params ShoppingWeek[] weeks)
    {
        var bytes = ShoppingPdf.Create(weeks, [Lunch, Dinner]);
        if (Environment.GetEnvironmentVariable("MEALY_PDF_DIR") is { Length: > 0 } folder)
            File.WriteAllBytes(Path.Combine(folder, $"{name}.pdf"), bytes);
        return PdfReader.Open(new MemoryStream(bytes), PdfDocumentOpenMode.Import);
    }

    private static ShoppingWeek Week(int number, int dishes, int items)
    {
        string[] names = ["Phở bò", "Cơm tấm sườn nướng", "Bánh mì thịt", "Spaghetti bolognese with extra cheese", "Salad"];
        string[] goods = ["Nước mắm", "Rice", "Thịt bò", "Extra virgin olive oil from the shop", "Trứng gà", "Đậu phụ"];
        string[] categories = ["Rau củ", "Meat & fish", "Pantry", "Dairy"];
        var from = First.AddDays(number * 7);
        return new ShoppingWeek(
            new DateRange(from, from.AddDays(6)),
            dishes == 0 ? [] : Enumerable.Range(0, 7).Where(d => d != 3).Select(d => Plan(
                number * 7 + d, Enumerable.Range(d, dishes).Select(n => names[n % names.Length]), Dinner, Lunch)).ToList(),
            Enumerable.Range(0, items)
                .Select(i => Item($"{goods[i % goods.Length]} {i}", categories[i * categories.Length / items], 12.5m * (i + 1)))
                .ToList(),
            number == 0 ? [new ShoppingExtra(Guid.NewGuid(), "Xà phòng", false, false)] : []);
    }

    private static Plan Plan(int day, IEnumerable<string> dishes, params MealType[] types) => new(
        Guid.NewGuid(), First.AddDays(day), types.Select(t => new Meal(Guid.NewGuid(), t, dishes
            .Select((name, i) => new MealDish(new Dish(Guid.NewGuid(), name, [], Main), isLeftover: i == 1))
            .ToList())).ToList());

    // Categories are told apart by id, so the same name has to give the same one.
    private static readonly Dictionary<string, IngredientCategory> Categories = [];

    private static IngredientAmount Item(string name, string category, decimal amount)
    {
        if (!Categories.TryGetValue(category, out var c))
            Categories[category] = c = new IngredientCategory(Guid.NewGuid(), category);
        return new IngredientAmount(new Ingredient(Guid.NewGuid(), name, Gram, c), amount);
    }
}
