using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using mealy.Dishes;
using mealy.Repositories;

namespace mealy.Ui;

/// <summary>
/// Dishes card: search, category and favourites filters come from outside; sorts by name, category or last eaten
/// (D19), ascending or descending; by last eaten, under headings for how long ago ("Last week", "Never"). Deletes inline and stars favourites on the tile; adding and editing are asked of the dish editor (D16). While <see cref="Picking"/> (dishes for a meal, D18)
/// nothing is added, edited or deleted: tiles show how often each dish was picked (<see cref="Counts"/>), and an
/// expanded tile a plus that raises <see cref="Picked"/> and a minus that raises <see cref="Unpicked"/>.
/// </summary>
public partial class DishList : PanelContainer
{
    private static readonly PackedScene RowScene = GD.Load<PackedScene>("res://Ui/DishRow.tscn");

    // Sort menu items; the index is the item id.
    private static readonly string[] SortNames = ["Name", "Category", "Last eaten"];
    private const int ByCategory = 1;
    private const int ByLastEaten = 2;
    private const int Ascending = 10;
    private const int Descending = 11;

    private static readonly Texture2D AscendingIcon = GD.Load<Texture2D>("res://Icons/ArrowUpNarrowWide.svg");
    private static readonly Texture2D DescendingIcon = GD.Load<Texture2D>("res://Icons/ArrowDownWideNarrow.svg");

    private Button _add = null!;
    private Label _summary = null!;
    private Control _divider = null!;
    private Label _notice = null!;
    private Label _error = null!;
    private Label _empty = null!;
    private InlineRows<DishRow> _rows = null!;

    private IReadOnlyList<Dish> _items = [];
    private IReadOnlyDictionary<Guid, DateOnly> _lastEaten = new Dictionary<Guid, DateOnly>();
    private string _search = "";
    private Guid? _categoryFilter;
    private bool _favoritesOnly;
    private int _sort;
    private bool _descending;
    private bool _picking;
    private IReadOnlyDictionary<Guid, int> _counts = new Dictionary<Guid, int>();

    public event Action? AddRequested;
    public event Action<Guid>? EditRequested;
    public event Action<Guid>? Picked;
    public event Action<Guid>? Unpicked;

    private App App => (App)GetTree().CurrentScene;

    public override void _Ready()
    {
        _add = GetNode<Button>("Layout/Header/Add");
        _add.Pressed += () => AddRequested?.Invoke();
        _summary = GetNode<Label>("Layout/Header/Summary");
        _divider = GetNode<Control>("Layout/Header/Divider");
        var sort = GetNode<MenuButton>("Layout/Header/Sort");
        var menu = sort.GetPopup();
        for (var i = 0; i < SortNames.Length; i++)
            menu.AddRadioCheckItem(SortNames[i], i);
        menu.AddSeparator();
        menu.AddRadioCheckItem("", Ascending);
        menu.AddRadioCheckItem("", Descending);
        menu.IdPressed += id =>
        {
            if (id is Ascending or Descending)
                _descending = id == Descending;
            else
                _sort = (int)id;
            ShowSort(sort);
            _rows.QueueRender();
        };
        ShowSort(sort);
        _notice = GetNode<Label>("Layout/Notice");
        _error = GetNode<Label>("Layout/Error");
        _empty = GetNode<Label>("Layout/Empty");
        _rows = new InlineRows<DishRow>(
            GetNode<Container>("Layout/Scroll/Rows"), _add, RowScene,
            ids: () => Ordered().Select(d => d.Id),
            matches: Matches,
            wire: Wire,
            show: ShowRow,
            modeChanged: () => SetError(""),
            rowsChanged: UpdateEmpty,
            heading: Heading);
    }

    public bool Picking
    {
        set
        {
            _picking = value;
            _add.Visible = !value;
            _rows.QueueRender();
        }
    }

    /// <summary>While picking: how many times each dish was picked. Updates the tiles in place, keeping focus.</summary>
    public IReadOnlyDictionary<Guid, int> Counts
    {
        set
        {
            _counts = value;
            _rows.Refresh();
        }
    }

    /// <summary>Short muted text beside the title, after a divider (hidden while empty), e.g. how many dishes the meal being picked for has.</summary>
    public string Summary
    {
        set
        {
            _summary.Text = value;
            _divider.Visible = value != "";
        }
    }

    public string Search
    {
        set
        {
            _search = value;
            _rows.QueueRender();
        }
    }

    public Guid? CategoryFilter
    {
        set
        {
            _categoryFilter = value;
            _rows.QueueRender();
        }
    }

    public bool FavoritesOnly
    {
        set
        {
            _favoritesOnly = value;
            _rows.QueueRender();
        }
    }

    /// <summary>Reloads the dishes (their ingredients and categories may have changed elsewhere).</summary>
    public void Reload(bool canAdd)
    {
        _add.Disabled = !canAdd;
        _notice.Visible = !canAdd && !_picking;
        LoadItems();
        SetError("");
        _rows.QueueRender();
    }

    /// <summary>Back from the editor: focuses the dish it edited, or Add.</summary>
    public void FocusAfterEditor(Guid? dish)
    {
        if (dish is { } id && Find(id) != null)
            _rows.Finish(focus: id);
        else
            _add.GrabFocus();
    }

    /// <summary>After the editor saved <paramref name="dish"/>: reloads and focuses it.</summary>
    public void ShowSaved(Guid dish)
    {
        LoadItems();
        SetError("");
        _rows.Finish(focus: dish);
    }

    private void Wire(DishRow row, Guid? id)
    {
        if (id is not { } itemId)
            return;
        row.FavoriteToggled += () => ToggleFavorite(itemId);
        if (_picking)
        {
            row.Picking = true;
            row.PickRequested += () => Picked?.Invoke(itemId);
            row.UnpickRequested += () => Unpicked?.Invoke(itemId);
            return;
        }

        row.EditRequested += () => EditRequested?.Invoke(itemId);
        row.DeleteConfirmed += ConfirmDelete;
    }

    private void ToggleFavorite(Guid id)
    {
        if (Find(id) is not { } dish)
            return;
        App.Dishes.SetFavorite(id, !dish.IsFavorite);
        LoadItems();
        if (_favoritesOnly)
            _rows.QueueRender(); // it may leave the list
        else
            _rows.Refresh(); // in place, keeping focus on the star
    }

    private void LoadItems()
    {
        _items = App.Dishes.GetAll();
        _lastEaten = App.Dishes.LastEaten(PlanDates.Today);
    }

    private void ConfirmDelete()
    {
        var name = Find(_rows.Target)?.Name ?? "";
        try
        {
            App.Dishes.Delete(_rows.Target);
        }
        catch (EntityInUseException)
        {
            _rows.ChangeMode(InlineMode.View);
            SetError($"Can't delete “{name}”: some meal plans still use it.");
            return;
        }

        LoadItems();
        SetError("");
        _rows.Finish();
    }

    private void ShowSort(MenuButton sort)
    {
        var menu = sort.GetPopup();
        for (var i = 0; i < SortNames.Length; i++)
            menu.SetItemChecked(menu.GetItemIndex(i), i == _sort);
        var (ascending, descending) = _sort == ByLastEaten
            ? ("Longest ago first", "Most recent first")
            : ("A to Z", "Z to A");
        menu.SetItemText(menu.GetItemIndex(Ascending), ascending);
        menu.SetItemText(menu.GetItemIndex(Descending), descending);
        menu.SetItemChecked(menu.GetItemIndex(Ascending), !_descending);
        menu.SetItemChecked(menu.GetItemIndex(Descending), _descending);
        sort.Text = SortNames[_sort];
        sort.Icon = _descending ? DescendingIcon : AscendingIcon;
        sort.TooltipText = $"Sort: {SortNames[_sort]}, {(_descending ? descending : ascending).ToLowerInvariant()}";
    }

    private void SetError(string text)
    {
        _error.Text = text;
        _error.Visible = text.Length > 0;
    }

    private Dish? Find(Guid id) => _items.FirstOrDefault(d => d.Id == id);

    // The repository orders by name; stable sorts keep names A to Z within a category or a day, either way.
    // Never eaten counts as longest ago.
    private IEnumerable<Dish> Ordered() => _sort switch
    {
        ByCategory => Sort(d => d.Category.Name, StringComparer.CurrentCultureIgnoreCase),
        ByLastEaten => Sort(d => _lastEaten.GetValueOrDefault(d.Id, DateOnly.MinValue), Comparer<DateOnly>.Default),
        _ => Sort(d => d.Name, StringComparer.CurrentCultureIgnoreCase),
    };

    private IEnumerable<Dish> Sort<TKey>(Func<Dish, TKey> key, IComparer<TKey> comparer) =>
        _descending ? _items.OrderByDescending(key, comparer) : _items.OrderBy(key, comparer);

    // Sorted by last eaten, dishes are grouped by how long ago that was.
    private string? Heading(Guid id) => _sort == ByLastEaten
        ? PlanDates.Ago(_lastEaten.TryGetValue(id, out var eaten) ? eaten : null, PlanDates.Today)
        : null;

    // The search matches the dish's name or any of its ingredients' (D16).
    private bool Matches(Guid id)
    {
        if (Find(id) is not { } dish
            || (_categoryFilter != null && dish.Category.Id != _categoryFilter)
            || (_favoritesOnly && !dish.IsFavorite))
            return false;
        var search = _search.Trim();
        return dish.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase)
            || dish.Ingredients.Any(i => i.Ingredient.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase));
    }

    private void ShowRow(DishRow row, Guid? id)
    {
        var dish = Find(id!.Value)!;
        if (dish.Id == _rows.Target && _rows.Mode == InlineMode.ConfirmingDelete)
            row.ShowDeleteConfirm(dish);
        else
            row.ShowItem(dish, _lastEaten.TryGetValue(dish.Id, out var eaten) ? eaten : null);
        row.ShowCount(_picking ? _counts.GetValueOrDefault(dish.Id) : 0);
    }

    private void UpdateEmpty()
    {
        _empty.Text =
            _items.Count == 0 ? "No dishes yet."
            : _favoritesOnly && !_items.Any(d => d.IsFavorite) ? "No favourites yet. Star a dish to add it."
            : "No matches.";
        _empty.Visible = _rows.IsEmpty;
    }
}
