using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using mealy.Repositories;

namespace mealy.Ui;

public partial class LookupList : PanelContainer
{
    private static readonly PackedScene RowScene = GD.Load<PackedScene>("res://Ui/LookupRow.tscn");

    [Export] public string Title { get; set; } = "";
    [Export] public Texture2D? Icon { get; set; }

    [Export] public string UsedBy { get; set; } = "";

    private sealed record Item(Guid Id, LookupDraft Values);

    private Label _error = null!;
    private Label _empty = null!;
    private TileGrid _grid = null!;
    private InlineRows<LookupRow> _rows = null!;

    private Func<IReadOnlyList<Item>> _load = () => [];
    private Action<Guid, LookupDraft> _save = (_, _) => { };
    private Action<Guid> _delete = _ => { };
    private Action<Guid, int>? _move;

    private IReadOnlyList<Item> _items = [];
    private string _filter = "";
    private LookupDraft _draft = new("");
    private bool _styled;

    public override void _Ready()
    {
        var title = GetNode<Button>("Layout/Header/Title");
        title.Text = Title;
        title.Icon = Icon;
        var add = GetNode<Button>("Layout/Header/Add");
        add.Pressed += StartAdding;
        _error = GetNode<Label>("Layout/Error");
        _empty = GetNode<Label>("Layout/Empty");
        _grid = GetNode<TileGrid>("Layout/Scroll/Rows");
        _rows = new InlineRows<LookupRow>(
            _grid, add, RowScene,
            ids: () => _items.Select(i => i.Id),
            matches: Matches,
            wire: Wire,
            show: ShowRow,
            modeChanged: () => SetError(""),
            rowsChanged: UpdateEmpty);

        // Clearing data changes the lists too. Also fires when an ancestor (the Lists tab) is shown or hidden.
        VisibilityChanged += () =>
        {
            if (!IsVisibleInTree())
                return;
            _items = _load();
            SetError("");
            _rows.QueueRender();
        };
    }

    /// <summary>A plain lookup: a name only.</summary>
    public void Bind<T>(IRepository<T> repository, Func<Guid, string, T> create, Func<T, string> nameOf)
        where T : IEntity =>
        Bind(repository, (id, draft) => create(id, draft.Name), e => new LookupDraft(nameOf(e)), styled: false);

    /// <summary>A styled lookup (D14): a name, a colour and an icon.</summary>
    public void Bind<T>(IRepository<T> repository, Func<Guid, string, string?, string?, T> create)
        where T : IStyledLookup =>
        Bind(
            repository, (id, draft) => create(id, draft.Name, draft.Color, draft.Icon),
            e => new LookupDraft(e.Name, e.Color, e.Icon), styled: true);

    /// <summary>
    /// A styled lookup the user orders (meal types, D18): tiles also move up and down, in one column so the order
    /// reads top to bottom.
    /// </summary>
    public void Bind<T>(IOrderedRepository<T> repository, Func<Guid, string, string?, string?, T> create)
        where T : IStyledLookup
    {
        Bind((IRepository<T>)repository, create);
        _move = repository.Move;
        _grid.MaxColumns = 1;
    }

    private void Bind<T>(IRepository<T> repository, Func<Guid, LookupDraft, T> create, Func<T, LookupDraft> read, bool styled)
        where T : IEntity
    {
        _load = () => repository.GetAll().Select(e => new Item(e.Id, read(e))).ToList();
        _save = (id, draft) => repository.Upsert(create(id, draft));
        _delete = repository.Delete;
        _styled = styled;
        _items = _load();
        _rows.QueueRender();
    }

    public string Filter
    {
        get => _filter;
        set
        {
            _filter = value;
            _rows.QueueRender();
        }
    }

    private void StartAdding()
    {
        _draft = new LookupDraft(_filter.Trim());
        _rows.ChangeMode(InlineMode.Adding);
    }

    private void Wire(LookupRow row, Guid? id)
    {
        row.Submitted += Submit;
        row.DraftChanged += draft => _draft = draft;
        row.DeleteConfirmed += ConfirmDelete;
        if (id is { } itemId)
        {
            row.Movable = _move != null;
            row.MoveRequested += offset => Move(itemId, offset);
            row.EditRequested += () =>
            {
                _draft = Find(itemId)!.Values;
                _rows.ChangeMode(InlineMode.Editing, itemId);
            };
        }
    }

    private void Submit(LookupDraft draft)
    {
        var name = draft.Name.Trim();
        if (name.Length == 0)
        {
            ShowSubmitError("Enter a name.");
            return;
        }

        var id = _rows.Mode == InlineMode.Adding ? Guid.NewGuid() : _rows.Target;
        try
        {
            _save(id, draft with { Name = name });
        }
        catch (DuplicateEntityException)
        {
            ShowSubmitError($"“{name}” already exists.");
            return;
        }

        Reload(focus: id);
    }

    private void ShowSubmitError(string text)
    {
        SetError(text);
        _rows.ActiveRow?.TakeFocus();
    }

    // Moves the tile in place, so it stays expanded with the button that moved it focused.
    private void Move(Guid id, int offset)
    {
        _move?.Invoke(id, offset);
        _items = _load();
        SetError("");
        _rows.Refresh();
    }

    private void ConfirmDelete()
    {
        var name = NameOf(_rows.Target);
        try
        {
            _delete(_rows.Target);
        }
        catch (EntityInUseException)
        {
            _rows.ChangeMode(InlineMode.View);
            SetError($"Can't delete “{name}”: some {UsedBy} still use it.");
            return;
        }

        Reload();
    }

    private void Reload(Guid? focus = null)
    {
        _items = _load();
        SetError("");
        _rows.Finish(focus);
    }

    private void SetError(string text)
    {
        _error.Text = text;
        _error.Visible = text.Length > 0;
    }

    private Item? Find(Guid id) => _items.FirstOrDefault(i => i.Id == id);

    private string NameOf(Guid id) => Find(id)?.Values.Name ?? "";

    private bool Matches(Guid id) =>
        Find(id)?.Values.Name.Contains(_filter.Trim(), StringComparison.CurrentCultureIgnoreCase) ?? false;

    private void ShowRow(LookupRow row, Guid? id)
    {
        if (id is not { } itemId)
            row.ShowEditor(_draft, "New name", _styled);
        else if (itemId == _rows.Target && _rows.Mode == InlineMode.Editing)
            row.ShowEditor(_draft, NameOf(itemId), _styled);
        else if (itemId == _rows.Target && _rows.Mode == InlineMode.ConfirmingDelete)
            row.ShowDeleteConfirm(Find(itemId)!.Values);
        else
        {
            var index = _items.ToList().FindIndex(i => i.Id == itemId);
            row.ShowItem(_items[index].Values, first: index == 0, last: index == _items.Count - 1);
        }
    }

    private void UpdateEmpty()
    {
        _empty.Text = _items.Count == 0 ? "Nothing here yet." : "No matches.";
        _empty.Visible = _rows.IsEmpty;
    }
}
