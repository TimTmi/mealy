using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace mealy.Ui;

/// <summary>
/// Resolves the colour and icon keys a lookup stores (D14): colours are the theme's <c>Palette</c> entries,
/// icons the SVGs in <c>Icons/Lookups/</c>, named by file name. A null or unknown key resolves to none.
/// </summary>
public static class LookupStyle
{
    private const string PaletteType = "Palette";
    private const string IconFolder = "res://Icons/Lookups/";

    private static readonly Theme Theme = GD.Load<Theme>("res://Ui/Theme.tres");

    /// <summary>Palette keys, by hue.</summary>
    public static IReadOnlyList<string> Colors { get; } =
        Theme.GetColorList(PaletteType).OrderBy(key => Theme.GetColor(key, PaletteType).H).ToList();

    /// <summary>Icon keys, by name. ListDirectory also sees through an export's import remaps.</summary>
    public static IReadOnlyList<string> Icons { get; } = ResourceLoader.ListDirectory(IconFolder)
        .Where(file => file.EndsWith(".svg", StringComparison.Ordinal))
        .Select(file => file[..^".svg".Length])
        .Order(StringComparer.Ordinal)
        .ToList();

    private static readonly HashSet<string> IconSet = [.. Icons];

    public static Color? ColorOf(string? key) =>
        key != null && Theme.HasColor(key, PaletteType) ? Theme.GetColor(key, PaletteType) : null;

    public static Texture2D? IconOf(string? key) =>
        key != null && IconSet.Contains(key) ? GD.Load<Texture2D>($"{IconFolder}{key}.svg") : null;

    /// <summary>"CakeSlice" → "Cake slice", "red" → "Red".</summary>
    public static string Label(string key)
    {
        var words = string.Concat(key.Select((c, i) => i > 0 && char.IsUpper(c) ? $" {char.ToLowerInvariant(c)}" : $"{c}"));
        return char.ToUpperInvariant(words[0]) + words[1..];
    }

    /// <summary>
    /// Fills a tile in its colour, or leaves it plain. SelfModulate tints only the tile's own styleboxes (fill,
    /// outline, focus ring), never its children, so text keeps its theme colour.
    /// </summary>
    public static void Tint(Control tile, string? colorKey)
    {
        var color = ColorOf(colorKey);
        tile.ThemeTypeVariation = color is null ? "Tile" : "TileTinted";
        tile.SelfModulate = color ?? Godot.Colors.White;
    }

    /// <summary>
    /// Shows a tile's icon in its rounded box (<c>IconBox</c>), the box filled in the same colour as the tile; the box
    /// hides when there is no icon.
    /// </summary>
    public static void ShowIcon(Control box, TextureRect view, string? iconKey, string? colorKey)
    {
        ShowIcon(view, iconKey, colorKey);
        box.Visible = view.Visible;
        box.SelfModulate = ColorOf(colorKey) ?? Godot.Colors.White;
    }

    /// <summary>Shows a lookup's icon, in its colour; hidden when there is none.</summary>
    public static void ShowIcon(TextureRect view, string? iconKey, string? colorKey)
    {
        view.Texture = IconOf(iconKey);
        view.Visible = view.Texture != null;
        view.SelfModulate = ColorOf(colorKey) ?? Godot.Colors.White;
    }
}
