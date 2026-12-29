using System;
using Godot;

namespace mealy.Ui;

/// <summary>
/// Grid of equal-width tiles: as many columns as fit at <see cref="MinTileWidth"/>, at least one and at most
/// <see cref="MaxColumns"/> (0 = no limit).
/// </summary>
public partial class TileGrid : GridContainer
{
    [Export] public float MinTileWidth { get; set; } = 240;
    [Export] public int MaxColumns { get; set; }

    public override void _Ready() => Resized += UpdateColumns;

    private void UpdateColumns()
    {
        var gap = GetThemeConstant("h_separation");
        var fit = Math.Max(1, (int)((Size.X + gap) / (MinTileWidth + gap)));
        Columns = MaxColumns > 0 ? Math.Min(fit, MaxColumns) : fit;
    }
}
