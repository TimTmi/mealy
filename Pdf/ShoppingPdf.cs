using System.Collections.Generic;
using System.IO;
using System.Linq;
using mealy.Plans;
using mealy.Shopping;
using PdfSharp;
using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;

namespace mealy.Pdf;

/// <summary>
/// The shopping list and its days' plan as an A4 PDF to print (D22): a page per week, with its plan as a table and
/// what is still to buy below. A week that doesn't fit is set smaller, and only then goes on to another page.
/// </summary>
public static class ShoppingPdf
{
    private const double LargestText = 11;
    private const double SmallestText = 8; // still easy to read on paper
    private const double TextStep = 0.5;

    static ShoppingPdf() => GlobalFontSettings.FontResolver = new EmbeddedFonts();

    /// <summary>"Mealy 2027-01-01 to 2027-01-07.pdf"; no slashes, and sorts by date.</summary>
    public static string FileName(DateRange dates) => dates.From == dates.To
        ? $"Mealy {dates.From:yyyy-MM-dd}.pdf"
        : $"Mealy {dates.From:yyyy-MM-dd} to {dates.To:yyyy-MM-dd}.pdf";

    /// <param name="mealTypes">Every meal type, in the order the table shows them.</param>
    public static byte[] Create(IReadOnlyList<ShoppingWeek> weeks, IReadOnlyList<MealType> mealTypes)
    {
        using var document = new PdfDocument();
        document.Info.Title = "Mealy shopping list";
        foreach (var drawings in weeks.SelectMany(week => Fit(week, mealTypes)))
        {
            var page = document.AddPage();
            page.Size = PageSize.A4;
            using var graphics = XGraphics.FromPdfPage(page);
            foreach (var draw in drawings)
                draw(graphics);
        }

        using var bytes = new MemoryStream();
        document.Save(bytes);
        return bytes.ToArray();
    }

    // The largest text that keeps the week on one page, if possible without breaking a word; else the smallest on as
    // many pages as it takes.
    private static IReadOnlyList<PageDrawing> Fit(ShoppingWeek week, IReadOnlyList<MealType> mealTypes)
    {
        IReadOnlyList<PageDrawing>? largest = null;
        for (var size = LargestText; ; size -= TextStep)
        {
            var layout = new WeekLayout(size);
            var pages = layout.Lay(week, mealTypes);
            if (pages.Count == 1)
            {
                if (!layout.HasBrokenWord)
                    return pages;
                largest ??= pages;
            }

            if (size <= SmallestText)
                return largest ?? pages;
        }
    }
}
