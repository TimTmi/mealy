using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace mealy.Ui;

/// <summary>Fills an <see cref="OptionButton"/> with entities and reads back the picked one's id.</summary>
public static class Picker
{
    public static List<Guid> Fill(
        OptionButton picker, IEnumerable<(Guid Id, string Name)> options, Guid? selected, string placeholder) =>
        Fill(picker, options.Select(o => (o.Id, o.Name, (IStyledLookup?)null)), selected, placeholder);

    /// <summary>
    /// Items show their lookup's icon (D14), drawn in its colour in the list. Shows the placeholder while nothing
    /// is picked, e.g. a new item or a deleted option.
    /// </summary>
    public static List<Guid> Fill(
        OptionButton picker, IEnumerable<(Guid Id, string Name, IStyledLookup? Style)> options, Guid? selected,
        string placeholder)
    {
        picker.Clear();
        var popup = picker.GetPopup();
        var ids = new List<Guid>();
        foreach (var (id, name, style) in options)
        {
            if (LookupStyle.IconOf(style?.Icon) is { } icon)
            {
                picker.AddIconItem(icon, name);
                popup.SetItemIconModulate(ids.Count, LookupStyle.ColorOf(style?.Color) ?? Colors.White);
            }
            else
                picker.AddItem(name);
            ids.Add(id);
        }

        picker.Selected = selected is { } s ? ids.IndexOf(s) : -1;
        if (picker.Selected < 0)
            picker.Text = placeholder;
        picker.TooltipText = placeholder;
        return ids;
    }

    public static Guid? Picked(OptionButton picker, List<Guid> ids) =>
        picker.Selected >= 0 ? ids[picker.Selected] : null;
}
