using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using mealy.Dishes;

namespace mealy.Ui;

/// <summary>
/// Search box, a favourites chip and category chips over the dishes card; Add and Edit swap the card for the dish editor (D16).
/// Reloads whenever it becomes visible. With <see cref="Picking"/> set it only browses: an expanded tile's plus and
/// minus raise <see cref="Picked"/> and <see cref="Unpicked"/> (the day editor's dish picker, D18).
/// </summary>
public partial class DishesTab : VBoxContainer
{
    private LineEdit _search = null!;
    private FlowContainer _chips = null!;
    private DishList _list = null!;
    private DishEditor _editor = null!;
    private IReadOnlyList<DishCategory> _categories = [];
    private Guid? _category;
    private bool _favoritesOnly;

    private static readonly Texture2D Star = GD.Load<Texture2D>("res://Icons/Star.svg");

    [Export] public bool Picking { get; set; }

    public event Action<Guid>? Picked;
    public event Action<Guid>? Unpicked;

    /// <summary>While picking: how many times each dish was picked, shown on its tile.</summary>
    public IReadOnlyDictionary<Guid, int> PickedCounts
    {
        set => _list.Counts = value;
    }

    /// <summary>Short muted text beside the dishes card's title.</summary>
    public string Summary
    {
        set => _list.Summary = value;
    }

    private App App => (App)GetTree().CurrentScene;

    public override void _Ready()
    {
        _search = GetNode<LineEdit>("Search");
        _chips = GetNode<FlowContainer>("Categories");
        _list = GetNode<DishList>("List");
        _editor = GetNode<DishEditor>("Editor");
        _search.TextChanged += text => _list.Search = text;
        _list.AddRequested += () => OpenEditor(null);
        _list.EditRequested += id => OpenEditor(id);
        _editor.Closed += CloseEditor;
        _list.Picking = Picking;
        _list.Picked += id => Picked?.Invoke(id);
        _list.Unpicked += id => Unpicked?.Invoke(id);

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
        _categories = App.DishCategories.GetAll();
        if (_categories.All(c => c.Id != _category))
            _category = null;

        foreach (var child in _chips.GetChildren())
        {
            _chips.RemoveChild(child);
            child.QueueFree();
        }

        // Narrows the category chosen below rather than being one of them (D19).
        var favorites = new Button
        {
            Text = "Favourites",
            Icon = Star,
            ToggleMode = true,
            ButtonPressed = _favoritesOnly,
            ThemeTypeVariation = "Chip",
        };
        favorites.Toggled += pressed =>
        {
            _favoritesOnly = pressed;
            _list.FavoritesOnly = pressed;
        };
        _chips.AddChild(favorites);
        _chips.AddChild(new VSeparator());

        var group = new ButtonGroup();
        AddChip("All", null, null, group);
        foreach (var category in _categories)
            AddChip(category.Name, category.Id, LookupStyle.IconOf(category.Icon), group);

        _list.CategoryFilter = _category;
        _list.FavoritesOnly = _favoritesOnly;
        _list.Reload(canAdd: _categories.Count > 0);
        // Its dish was cleared: saving would bring it back.
        if (_editor.Visible && _editor.DishId is { } edited && App.Dishes.GetById(edited) == null)
            ShowEditor(false);
        if (_editor.Visible)
            _editor.Refresh(_categories, App.Ingredients.GetAll());
    }

    public void FocusSearch() => _search.GrabFocus();

    private void OpenEditor(Guid? id)
    {
        var dish = id is { } dishId ? App.Dishes.GetById(dishId) : null;
        if (id != null && dish == null)
        {
            Reload(); // deleted meanwhile
            return;
        }

        _editor.Open(dish, _category, _categories, App.Ingredients.GetAll());
        ShowEditor(true);
    }

    private void CloseEditor(Guid? dish, bool saved)
    {
        ShowEditor(false);
        if (saved)
            _list.ShowSaved(dish!.Value);
        else
            _list.FocusAfterEditor(dish);
    }

    private void ShowEditor(bool editing)
    {
        _search.Visible = _chips.Visible = _list.Visible = !editing;
        _editor.Visible = editing;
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
