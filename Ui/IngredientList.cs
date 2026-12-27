using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using mealy.Ingredients;
using mealy.Repositories;

namespace mealy.Ui;

/// <summary>Ingredients card: search, category filter and sort come from outside; adds, edits and deletes inline.</summary>
public partial class IngredientList : PanelContainer
{
    private static readonly PackedScene RowScene = GD.Load<PackedScene>("res://Ui/IngredientRow.tscn");

    private Button _add = null!;
    private Label _notice = null!;
    private Label _error = null!;
    private Label _empty = null!;
    private InlineRows<IngredientRow> _rows = null!;

    private IReadOnlyList<Ingredient> _items = [];
    private IReadOnlyList<Unit> _units = [];
    private IReadOnlyList<IngredientCategory> _categories = [];
    private string _search = "";
    private Guid? _categoryFilter;
    private bool _sortByCategory;
    private IngredientDraft _draft = new("", null, null);

    private App App => (App)GetTree().CurrentScene;

    public override void _Ready()
    {
        _add = GetNode<Button>("Layout/Header/Add");
        _add.Pressed += StartAdding;
        GetNode<Button>("Layout/Header/Sort").Toggled += byCategory =>
        {
            _sortByCategory = byCategory;
            _rows.QueueRender();
        };
        _notice = GetNode<Label>("Layout/Notice");
        _error = GetNode<Label>("Layout/Error");
        _empty = GetNode<Label>("Layout/Empty");
        _rows = new InlineRows<IngredientRow>(
            GetNode<VBoxContainer>("Layout/Scroll/Rows"), _add, RowScene,
            ids: () => Ordered().Select(i => i.Id),
            matches: Matches,
            wire: Wire,
            show: ShowRow,
            modeChanged: () => SetError(""),
            rowsChanged: UpdateEmpty);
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

    /// <summary>Reloads ingredients, units and categories: the Lists tab may have changed them.</summary>
    public void Reload()
    {
        _units = App.Units.GetAll();
        _categories = App.IngredientCategories.GetAll();
        var missing = (_units.Count == 0, _categories.Count == 0) switch
        {
            (true, true) => "a unit and an ingredient category",
            (true, false) => "a unit",
            (false, true) => "an ingredient category",
            _ => null,
        };
        _add.Disabled = missing != null;
        _notice.Text = $"To add ingredients, first add {missing} in the Lists tab.";
        _notice.Visible = missing != null;

        _items = App.Ingredients.GetAll();
        SetError("");
        if (_rows.Mode == InlineMode.Adding && missing != null)
            _rows.Finish();
        else
            _rows.QueueRender();
    }

    private void StartAdding()
    {
        _draft = new IngredientDraft(_search.Trim(), null, _categoryFilter);
        _rows.ChangeMode(InlineMode.Adding);
    }

    private void Wire(IngredientRow row, Guid? id)
    {
        row.Submitted += Submit;
        row.DraftChanged += draft => _draft = draft;
        row.DeleteConfirmed += ConfirmDelete;
        if (id is { } itemId)
        {
            row.EditRequested += () =>
            {
                var item = Find(itemId)!;
                _draft = new IngredientDraft(item.Name, item.Unit.Id, item.Category.Id);
                _rows.ChangeMode(InlineMode.Editing, itemId);
            };
        }
    }

    private void Submit(IngredientDraft draft)
    {
        var name = draft.Name.Trim();
        var unit = _units.FirstOrDefault(u => u.Id == draft.UnitId);
        var category = _categories.FirstOrDefault(c => c.Id == draft.CategoryId);
        var problem = name.Length == 0 ? "Enter a name."
            : unit == null ? "Pick a unit."
            : category == null ? "Pick a category."
            : null;
        if (problem != null)
        {
            ShowSubmitError(problem);
            return;
        }

        var id = _rows.Mode == InlineMode.Adding ? Guid.NewGuid() : _rows.Target;
        try
        {
            App.Ingredients.Upsert(new Ingredient(id, name, unit!, category!));
        }
        catch (DuplicateEntityException)
        {
            ShowSubmitError($"“{name}” already exists.");
            return;
        }

        _items = App.Ingredients.GetAll();
        SetError("");
        _rows.Finish(focus: id);
    }

    private void ShowSubmitError(string text)
    {
        SetError(text);
        _rows.ActiveRow?.TakeFocus();
    }

    private void ConfirmDelete()
    {
        var name = Find(_rows.Target)?.Name ?? "";
        try
        {
            App.Ingredients.Delete(_rows.Target);
        }
        catch (EntityInUseException)
        {
            _rows.ChangeMode(InlineMode.View);
            SetError($"Can't delete “{name}”: some dishes still use it.");
            return;
        }

        _items = App.Ingredients.GetAll();
        SetError("");
        _rows.Finish();
    }

    private void SetError(string text)
    {
        _error.Text = text;
        _error.Visible = text.Length > 0;
    }

    private Ingredient? Find(Guid id) => _items.FirstOrDefault(i => i.Id == id);

    // The repository orders by name; a stable sort by category keeps names in order within one.
    private IEnumerable<Ingredient> Ordered() =>
        _sortByCategory ? _items.OrderBy(i => i.Category.Name, StringComparer.CurrentCultureIgnoreCase) : _items;

    private bool Matches(Guid id) =>
        Find(id) is { } item
        && item.Name.Contains(_search.Trim(), StringComparison.CurrentCultureIgnoreCase)
        && (_categoryFilter == null || item.Category.Id == _categoryFilter);

    private void ShowRow(IngredientRow row, Guid? id)
    {
        if (id is not { } itemId)
            row.ShowEditor(_draft, "New ingredient", _units, _categories);
        else if (itemId == _rows.Target && _rows.Mode == InlineMode.Editing)
            row.ShowEditor(_draft, Find(itemId)!.Name, _units, _categories);
        else if (itemId == _rows.Target && _rows.Mode == InlineMode.ConfirmingDelete)
            row.ShowDeleteConfirm(Find(itemId)!.Name);
        else
            row.ShowItem(Find(itemId)!);
    }

    private void UpdateEmpty()
    {
        _empty.Text = _items.Count == 0 ? "No ingredients yet." : "No matches.";
        _empty.Visible = _rows.IsEmpty;
    }
}
