using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using mealy.Plans;
using mealy.Shopping;
using mealy.Ui;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace mealy.Pdf;

/// <summary>
/// Lays one week out on A4 pages with one text size (D22). All of it is placed line by line, so whatever is too long
/// for a page goes on in the next column or page; nothing is cut off. Measures are in points.
/// </summary>
internal sealed class WeekLayout
{
    private const double PageWidth = 595;
    private const double PageHeight = 842;
    private const double Margin = 36;
    private const double Width = PageWidth - 2 * Margin;
    private const double Bottom = PageHeight - Margin;
    private const double TypeWidth = 62;
    private const double Padding = 4;
    private const int ListColumns = 3;
    private const double ColumnGap = 18;
    private const double ColumnWidth = (Width - (ListColumns - 1) * ColumnGap) / ListColumns;

    private static readonly XPdfFontOptions Embedded = new(PdfFontEncoding.Unicode);
    private static readonly XPen Border = new(XColors.Gray, 0.5);
    private static readonly XBrush Shade = new XSolidBrush(XColor.FromGrayScale(0.92));

    private readonly double _size;
    private readonly double _lineHeight;
    private readonly XFont _regular;
    private readonly XFont _bold;
    private readonly XFont _title;
    private readonly XGraphics _measure =
        XGraphics.CreateMeasureContext(new XSize(PageWidth, PageHeight), XGraphicsUnit.Point, XPageDirection.Downwards);

    private readonly List<PageDrawing> _pages = [];
    private string _heading = "";
    private double _y;

    /// <summary>Whether a word had to be broken because it is wider than its cell or column.</summary>
    public bool HasBrokenWord { get; private set; }

    public WeekLayout(double size)
    {
        _size = size;
        _lineHeight = size * 1.4; // room for stacked accents, e.g. "Ấ"
        _regular = new XFont("Noto Sans", size, XFontStyleEx.Regular, Embedded);
        _bold = new XFont("Noto Sans", size, XFontStyleEx.Bold, Embedded);
        _title = new XFont("Noto Sans", 14, XFontStyleEx.Bold, Embedded);
    }

    // A line of a table cell. A dish's further lines are indented, to tell them from the next dish.
    private sealed record CellLine(string Text, double Indent);

    // A line of the shopping list; KeepWithNext when the next one belongs to it.
    private sealed record ListLine(
        string Text, XFont Font, double Indent = 0, bool HasBox = false, string Amount = "", bool KeepWithNext = false);

    public IReadOnlyList<PageDrawing> Lay(ShoppingWeek week, IReadOnlyList<MealType> mealTypes)
    {
        _heading = PlanDates.Range(week.Dates.From, week.Dates.To);
        StartPage();
        LayPlan(week, mealTypes);
        _y += _lineHeight;
        LayList(week);
        return _pages;
    }

    private void StartPage()
    {
        var text = _pages.Count == 0 ? _heading : $"{_heading} (continued)";
        _pages.Add([]);
        _y = Margin;
        DrawText(text, _title, Margin, 14);
        _y += 26;
    }

    // Days across, meal types down; only the types this week uses.
    private void LayPlan(ShoppingWeek week, IReadOnlyList<MealType> mealTypes)
    {
        var days = Enumerable.Range(0, week.Dates.To.DayNumber - week.Dates.From.DayNumber + 1)
            .Select(week.Dates.From.AddDays).ToList();
        var dayWidth = (Width - TypeWidth) / days.Count;
        var dishes = week.Plans
            .SelectMany(p => p.Meals.SelectMany(m => m.Dishes.Select(d => (p.Date, Type: m.Type.Id, Dish: d))))
            .ToLookup(d => (d.Date, d.Type), d => d.Dish);
        var types = mealTypes.Where(t => days.Any(day => dishes.Contains((day, t.Id)))).ToList();
        if (types.Count == 0)
        {
            DrawText("Nothing planned", _regular, Margin);
            _y += _lineHeight;
            return;
        }

        var header = days.Select(day => Cell([PlanDates.ShortDay(day)], _bold, dayWidth)).Prepend([]).ToList();
        LayRow(header, isHeader: true);
        foreach (var type in types)
        {
            var row = days
                .Select(day => Cell(
                    dishes[(day, type.Id)].Select(d => d.IsLeftover ? $"{d.Dish.Name} (leftover)" : d.Dish.Name),
                    _regular, dayWidth))
                .Prepend(Cell([type.Name], _bold, TypeWidth))
                .ToList();
            LayRow(row, isHeader: false);
        }

        void LayRow(List<List<CellLine>> cells, bool isHeader)
        {
            var count = cells.Max(c => c.Count);
            // Moves on whole if the rest of the page is too short but a page of its own is not.
            var isWholeOnNewPage = HeightOf(count) + HeightOf(header.Max(c => c.Count)) <= Bottom - Margin - 26;
            for (var first = 0; first < count;)
            {
                var room = (int)((Bottom - _y - 2 * Padding) / _lineHeight);
                if (room < 1 || room < count - first && first == 0 && isWholeOnNewPage)
                {
                    StartPage();
                    LayRow(header, isHeader: true);
                    continue;
                }

                var lines = Math.Min(room, count - first);
                DrawRow(cells, first, lines, isHeader);
                first += lines;
            }
        }

        double HeightOf(int lines) => lines * _lineHeight + 2 * Padding;

        void DrawRow(List<List<CellLine>> cells, int first, int lines, bool isHeader)
        {
            var height = HeightOf(lines);
            var x = Margin;
            for (var i = 0; i < cells.Count; i++)
            {
                var width = i == 0 ? TypeWidth : dayWidth;
                var isShaded = isHeader || i == 0;
                var box = new XRect(x, _y, width, height);
                _pages[^1].Add(g => g.DrawRectangle(Border, isShaded ? Shade : XBrushes.White, box));
                var top = _y;
                _y += Padding;
                foreach (var line in cells[i].Skip(first).Take(lines))
                {
                    DrawText(line.Text, isShaded ? _bold : _regular, x + Padding + line.Indent);
                    _y += _lineHeight;
                }
                _y = top;
                x += width;
            }

            _y += height;
        }
    }

    private List<CellLine> Cell(IEnumerable<string> texts, XFont font, double width)
    {
        var indent = _size * 0.6;
        return texts
            .SelectMany(text => Wrap(text, font, width - 2 * Padding, width - 2 * Padding - indent)
                .Select((line, i) => new CellLine(line, i == 0 ? 0 : indent)))
            .ToList();
    }

    // By category in columns, read down each one; as short as they can be, so they end up about even.
    private void LayList(ShoppingWeek week)
    {
        var lines = ListLines(week);
        var titleHeight = _lineHeight * 1.5;
        if (_y + titleHeight + 3 * _lineHeight > Bottom)
            StartPage();
        DrawText("Shopping list", _title, Margin, 14);
        _y += Math.Max(titleHeight, 22);
        if (lines.Count == 0)
        {
            DrawText("Nothing left to buy", _regular, Margin);
            return;
        }

        for (var next = 0; next < lines.Count;)
        {
            var most = Math.Max(0, (int)((Bottom - _y) / _lineHeight));
            var columns = Enumerable.Range(1, most)
                .Select(rows => FillColumns(lines, next, rows))
                .FirstOrDefault(c => c[^1].End == lines.Count) ?? FillColumns(lines, next, most);
            var top = _y;
            for (var i = 0; i < columns.Count; i++)
            {
                _y = top;
                foreach (var line in lines[columns[i].Start..columns[i].End])
                    DrawListLine(line, Margin + i * (ColumnWidth + ColumnGap));
            }

            next = columns[^1].End;
            if (next < lines.Count)
                StartPage();
        }
    }

    private List<ListLine> ListLines(ShoppingWeek week)
    {
        var lines = new List<ListLine>();
        foreach (var category in week.Items.GroupBy(i => i.Ingredient.Category.Id))
        {
            AddHeading(category.First().Ingredient.Category.Name);
            foreach (var item in category)
                AddItem(item.Ingredient.Name, Clean(ShoppingText.Amount(item.Amount, item.Ingredient)));
        }

        if (week.Extras.Count > 0)
            AddHeading(ShoppingText.Extras);
        foreach (var extra in week.Extras)
            AddItem(extra.Name, "");
        return lines;

        void AddHeading(string text)
        {
            if (lines.Count > 0)
                lines.Add(new ListLine("", _regular)); // air between categories
            lines.AddRange(Wrap(text, _bold, ColumnWidth, ColumnWidth)
                .Select(line => new ListLine(line, _bold, KeepWithNext: true)));
        }

        // The amount stands at the right of the first line, or below the name if it would leave that no room.
        void AddItem(string name, string amount)
        {
            var indent = _size * 1.3;
            var width = ColumnWidth - indent;
            var amountWidth = amount.Length == 0 ? 0 : WidthOf(amount, _regular) + _size;
            var isBeside = amountWidth <= width / 2;
            var texts = Wrap(name, _regular, isBeside ? width - amountWidth : width, width);
            if (!isBeside)
                texts.AddRange(Wrap(amount, _regular, width, width));
            lines.AddRange(texts.Select((text, i) => new ListLine(
                text, _regular, indent, i == 0, i == 0 && isBeside ? amount : "", i < texts.Count - 1)));
        }
    }

    // How far the lines from the given one on get in columns of this many rows. Lines that belong together move to
    // the next column together, unless even a whole page is too short for them.
    private List<(int Start, int End)> FillColumns(List<ListLine> lines, int start, int rows)
    {
        var rowsOnAPage = (int)((Bottom - Margin - 26) / _lineHeight);
        var columns = new List<(int Start, int End)>();
        var next = start;
        while (columns.Count < ListColumns)
        {
            while (next < lines.Count && lines[next].Text.Length == 0)
                next++; // no air at the top of a column
            var first = next;
            while (next < lines.Count && next - first < rows)
            {
                var together = lines.Skip(next).TakeWhile(l => l.KeepWithNext).Count() + 1;
                if (together > rows - (next - first) && together <= rowsOnAPage)
                    break;
                next++;
            }

            columns.Add((first, next));
        }

        return columns;
    }

    private void DrawListLine(ListLine line, double x)
    {
        if (line.HasBox)
        {
            var side = _size * 0.8;
            var box = new XRect(x, _y + _size * 0.3, side, side);
            _pages[^1].Add(g => g.DrawRectangle(Border, box));
        }

        DrawText(line.Text, line.Font, x + line.Indent);
        if (line.Amount.Length > 0)
            DrawText(line.Amount, _regular, x + ColumnWidth - WidthOf(line.Amount, _regular));
        _y += _lineHeight;
    }

    // At the current height, without moving on.
    private void DrawText(string text, XFont font, double x, double? size = null)
    {
        var baseline = _y + (size ?? _size) * 1.05;
        _pages[^1].Add(g => g.DrawString(text, font, XBrushes.Black, x, baseline));
    }

    private double WidthOf(string text, XFont font) => _measure.MeasureString(text, font).Width;

    // Accents may be stored apart from their letters, which the font would not put together.
    private static string Clean(string text) => text.Normalize(NormalizationForm.FormC);

    /// <summary>Breaks a text between words, and inside one only if it is wider than a line.</summary>
    private List<string> Wrap(string text, XFont font, double firstWidth, double width)
    {
        var lines = new List<string>();
        var line = "";
        foreach (var word in Clean(text).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var longer = line.Length == 0 ? word : $"{line} {word}";
            if (Fits(longer))
            {
                line = longer;
                continue;
            }

            if (line.Length > 0)
                lines.Add(line);
            line = "";
            var letters = StringInfo.GetTextElementEnumerator(word);
            while (letters.MoveNext())
            {
                var letter = letters.GetTextElement();
                if (line.Length > 0 && !Fits(line + letter))
                {
                    lines.Add(line);
                    line = "";
                    HasBrokenWord = true;
                }

                line += letter;
            }
        }

        lines.Add(line);
        return lines;

        bool Fits(string candidate) => WidthOf(candidate, font) <= (lines.Count == 0 ? firstWidth : width);
    }
}
