using System.Linq;
using Godot;

namespace mealy.Ui;

/// <summary>A panel that looks like a chip, for one with controls in it: a <c>Layout</c> box of labels and fields.</summary>
public partial class ChipBox : PanelContainer
{
    private StringName? _normal; // the variation the scene gave it

    /// <summary>Makes it look pressed or not.</summary>
    public void ShowPressed(bool pressed)
    {
        _normal ??= ThemeTypeVariation;
        ThemeTypeVariation = pressed ? "ChipBoxPressed" : _normal;
        foreach (var label in GetNode("Layout").GetChildren().OfType<Label>())
            label.ThemeTypeVariation = pressed ? "OnAccentLabel" : "MutedLabel";
    }
}
