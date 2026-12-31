using System;
using Godot;

namespace mealy.Ui;

/// <summary>A one-line label with its text crossed out: something removed that can still be restored.</summary>
public partial class StruckLabel : Label
{
    public override void _Draw()
    {
        var text = GetThemeFont("font").GetStringSize(Text, fontSize: GetThemeFontSize("font_size"));
        var y = Mathf.Round(Size.Y / 2) + 1;
        DrawLine(new Vector2(0, y), new Vector2(Math.Min(text.X, Size.X), y), GetThemeColor("font_color"), 1);
    }
}
