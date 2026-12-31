using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace mealy.Ui;

/// <summary>
/// Grid of equal-width tiles: as many columns as fit at <see cref="MinTileWidth"/>, at least one and at most
/// <see cref="MaxColumns"/> (0 = no limit); each row as tall as its tallest tile. A <see cref="TileHeading"/>
/// or <see cref="HSeparator"/> child starts a new row and spans the full width. Gaps are the theme's <c>h_separation</c> and <c>v_separation</c>.
/// </summary>
public partial class TileGrid : Container
{
    [Export] public float MinTileWidth { get; set; } = 240;
    [Export] public int MaxColumns { get; set; }

    public override void _Ready() => Resized += UpdateMinimumSize; // the height depends on how many columns fit

    public override void _Notification(int what)
    {
        if (what == NotificationSortChildren)
            Layout(place: true);
    }

    public override Vector2 _GetMinimumSize()
    {
        var width = Children().Select(c => c.GetCombinedMinimumSize().X).DefaultIfEmpty(0).Max();
        return new Vector2(width, Layout(place: false));
    }

    // Places the children (or only measures them) and returns the height they take.
    private float Layout(bool place)
    {
        var hGap = GetThemeConstant("h_separation");
        var vGap = GetThemeConstant("v_separation");
        var width = Size.X;
        var fit = Math.Max(1, (int)((width + hGap) / (MinTileWidth + hGap)));
        var columns = MaxColumns > 0 ? Math.Min(fit, MaxColumns) : fit;
        var tileWidth = (width - hGap * (columns - 1)) / columns;

        var y = 0f;
        var started = false;
        var row = new List<Control>();

        void Place(Control child, float x, float top, float w, float h)
        {
            if (place)
                FitChildInRect(child, new Rect2(x, top, w, h));
        }

        void EndRow()
        {
            if (row.Count == 0)
                return;
            var height = row.Max(c => c.GetCombinedMinimumSize().Y);
            for (var i = 0; i < row.Count; i++)
                Place(row[i], i * (tileWidth + hGap), y, tileWidth, height);
            y += height + vGap;
            row.Clear();
        }

        foreach (var child in Children())
        {
            started = true;
            if (child is TileHeading or HSeparator)
            {
                EndRow();
                var height = child.GetCombinedMinimumSize().Y;
                Place(child, 0, y, width, height);
                y += height + vGap;
                continue;
            }

            row.Add(child);
            if (row.Count == columns)
                EndRow();
        }
        EndRow();
        return started ? y - vGap : 0;
    }

    private IEnumerable<Control> Children() =>
        GetChildren().OfType<Control>().Where(c => c.Visible && !c.TopLevel);
}
