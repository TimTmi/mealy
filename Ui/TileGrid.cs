using System;
using Godot;

namespace mealy.Ui;

/// <summary>Grid of equal-width tiles: as many columns as fit at <see cref="MinTileWidth"/>, at least one.</summary>
public partial class TileGrid : GridContainer
{
    [Export] public float MinTileWidth { get; set; } = 240;

    public override void _Ready() => Resized += UpdateColumns;

    private void UpdateColumns()
    {
        var gap = GetThemeConstant("h_separation");
        Columns = Math.Max(1, (int)((Size.X + gap) / (MinTileWidth + gap)));
    }
}
