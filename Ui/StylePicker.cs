using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace mealy.Ui;

/// <summary>Picks a lookup's colour (a row of swatches, "none" first) and icon (a picker, "No icon" first).</summary>
public partial class StylePicker : VBoxContainer
{
    private static readonly Texture2D Check = GD.Load<Texture2D>("res://Icons/Check.svg");

    private Container _swatches = null!;
    private OptionButton _icon = null!;
    private readonly ButtonGroup _group = new();
    private readonly List<(string? Key, Button Swatch)> _swatchList = [];

    public string? Color { get; private set; }
    public string? Icon => _icon.Selected > 0 ? LookupStyle.Icons[_icon.Selected - 1] : null;

    public event Action? Changed;

    public override void _Ready()
    {
        _swatches = GetNode<Container>("Swatches");
        _icon = GetNode<OptionButton>("Icon");

        AddSwatch(null);
        foreach (var key in LookupStyle.Colors)
            AddSwatch(key);

        _icon.AddItem("No icon");
        foreach (var key in LookupStyle.Icons)
            _icon.AddIconItem(LookupStyle.IconOf(key)!, LookupStyle.Label(key));
        _icon.ItemSelected += _ => Changed?.Invoke();
    }

    /// <summary>Shows the given keys; unknown ones show as none. Raises no event.</summary>
    public void Show(string? color, string? icon)
    {
        Color = LookupStyle.ColorOf(color) is null ? null : color;
        foreach (var (key, swatch) in _swatchList)
            swatch.SetPressedNoSignal(key == Color);
        _icon.Selected = LookupStyle.Icons.ToList().IndexOf(icon ?? "") + 1;
    }

    private void AddSwatch(string? key)
    {
        var swatch = new Button
        {
            ToggleMode = true,
            ButtonGroup = _group,
            Icon = Check,
            TooltipText = key is null ? "No colour" : LookupStyle.Label(key),
            ThemeTypeVariation = key is null ? "SwatchNone" : "Swatch",
            SelfModulate = LookupStyle.ColorOf(key) ?? Colors.White,
            MouseDefaultCursorShape = CursorShape.PointingHand,
        };
        swatch.Toggled += pressed =>
        {
            if (!pressed)
                return;
            Color = key;
            Changed?.Invoke();
        };
        _swatches.AddChild(swatch);
        _swatchList.Add((key, swatch));
    }
}
