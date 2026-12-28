using System;
using System.Linq;
using Godot;

namespace mealy.Ui;

/// <summary>Search box and category chips over the ingredients card. Reloads whenever it becomes visible.</summary>
public partial class IngredientsTab : VBoxContainer
{
    private FlowContainer _chips = null!;
    private IngredientList _list = null!;
    private Guid? _category;

    public override void _Ready()
    {
        _chips = GetNode<FlowContainer>("Categories");
        _list = GetNode<IngredientList>("List");
        GetNode<LineEdit>("Search").TextChanged += text => _list.Search = text;

        // Also fires when an ancestor (the Dishes screen, the tab) is shown or hidden.
        VisibilityChanged += () =>
        {
            if (IsVisibleInTree())
                Reload();
        };
        if (IsVisibleInTree())
            Reload();
    }

    private void Reload()
    {
        var categories = ((App)GetTree().CurrentScene).IngredientCategories.GetAll();
        if (categories.All(c => c.Id != _category))
            _category = null;

        foreach (var child in _chips.GetChildren())
        {
            _chips.RemoveChild(child);
            child.QueueFree();
        }

        var group = new ButtonGroup();
        AddChip("All", null, null, group);
        foreach (var category in categories)
            AddChip(category.Name, category.Id, LookupStyle.IconOf(category.Icon), group);

        _list.CategoryFilter = _category;
        _list.Reload();
    }

    private void AddChip(string text, Guid? category, Texture2D? icon, ButtonGroup group)
    {
        var chip = new Button
        {
            Text = text,
            Icon = icon,
            ToggleMode = true,
            ButtonGroup = group,
            ButtonPressed = category == _category,
            ThemeTypeVariation = "Chip",
        };
        chip.Toggled += pressed =>
        {
            if (!pressed)
                return;
            _category = category;
            _list.CategoryFilter = category;
        };
        _chips.AddChild(chip);
    }
}
