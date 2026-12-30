using Godot;

namespace mealy.Ui;

/// <summary>A label that starts a new row of a <see cref="TileGrid"/>, spanning its width, e.g. a group of dishes.</summary>
public partial class TileHeading : Label
{
    public TileHeading(string text)
    {
        Text = text;
        ThemeTypeVariation = "TileHeading";
    }

    // Godot instantiates scripts through a parameterless constructor.
    public TileHeading() : this("") { }
}
