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

    private enum Mode { View, Adding, Editing, ConfirmingDelete }

    private sealed record Item(Guid Id, string Name);

    private Button _add = null!;
    private Label _error = null!;
    private VBoxContainer _rows = null!;
    private Label _empty = null!;

    private Func<IReadOnlyList<Item>> _load = () => [];
    private Action<Guid, string> _save = (_, _) => { };
    private Action<Guid> _delete = _ => { };

    private IReadOnlyList<Item> _items = [];
    private string _filter = "";
    private Mode _mode;
    private Guid _target;
    private string _draft = "";
    private bool _renderQueued;
    private Guid? _focusAfterRender;

    private readonly Dictionary<Guid, LookupRow> _rowById = [];
    private LookupRow? _addRow;

    public override void _Ready()
    {
        var title = GetNode<Button>("Layout/Header/Title");
        title.Text = Title;
        title.Icon = Icon;
        _add = GetNode<Button>("Layout/Header/Add");
        _add.Pressed += StartAdding;
        _error = GetNode<Label>("Layout/Error");
        _rows = GetNode<VBoxContainer>("Layout/Scroll/Rows");
        _empty = GetNode<Label>("Layout/Empty");
    }

    public void Bind<T>(IRepository<T> repository, Func<Guid, string, T> create, Func<T, string> nameOf)
        where T : IEntity
    {
        _load = () => repository.GetAll().Select(e => new Item(e.Id, nameOf(e))).ToList();
        _save = (id, name) => repository.Upsert(create(id, name));
        _delete = repository.Delete;
        _items = _load();
        QueueRender();
    }

    public string Filter
    {
        get => _filter;
        set
        {
            _filter = value;
            QueueRender();
        }
    }

    private void StartAdding() => ChangeMode(Mode.Adding, Guid.Empty, _filter.Trim());

    // Starting or ending an action only switches the rows involved, which are already laid
    // out, so focus can move to them at once. Rows are rebuilt only when the content changes.
    private void ChangeMode(Mode mode, Guid target = default, string draft = "")
    {
        var previous = ActiveRow();
        var previousTarget = _target;
        var wasAdding = _mode == Mode.Adding;
        _mode = mode;
        _target = target;
        _draft = draft;
        SetError("");
        if (_renderQueued)
            return; // the pending rebuild shows the new mode

        if (wasAdding && _addRow != null)
        {
            // Hidden, not removed: this may run inside the row's own signal.
            _addRow.Hide();
            _addRow.QueueFree();
            _addRow = null;
            if (mode == Mode.View)
                _add.GrabFocus();
        }
        else if (previous != null)
        {
            ShowRow(previous, previousTarget);
            if (mode == Mode.View)
                previous.TakeFocus();
        }

        if (mode == Mode.Adding)
        {
            _addRow = AddRow();
            _rows.MoveChild(_addRow, 0);
            _addRow.ShowEditor(_draft, "New name");
            _addRow.TakeFocusAfterLayout();
        }
        else if (ActiveRow() is { } row)
        {
            ShowRow(row, target);
            row.TakeFocus();
        }

        UpdateEmpty();

        // A row kept on screen only because it was being edited leaves with the next rebuild.
        if (previous != null && !wasAdding && !Matches(previousTarget))
            QueueRender();
    }

    private void Submit(string text)
    {
        var name = text.Trim();
        if (name.Length == 0)
        {
            ShowSubmitError("Enter a name.");
            return;
        }

        var id = _mode == Mode.Adding ? Guid.NewGuid() : _target;
        try
        {
            _save(id, name);
        }
        catch (DuplicateEntityException)
        {
            ShowSubmitError($"“{name}” already exists.");
            return;
        }

        _mode = Mode.View;
        _focusAfterRender = id;
        Reload();
    }

    private void ShowSubmitError(string text)
    {
        SetError(text);
        ActiveRow()?.TakeFocus();
    }

    private void ConfirmDelete()
    {
        var name = _items.FirstOrDefault(i => i.Id == _target)?.Name ?? "";
        try
        {
            _delete(_target);
        }
        catch (EntityInUseException)
        {
            ChangeMode(Mode.View);
            SetError($"Can't delete “{name}”: some {UsedBy} still use it.");
            return;
        }

        _mode = Mode.View;
        Reload();
    }

    private void Reload()
    {
        _items = _load();
        SetError("");
        QueueRender();
    }

    private void SetError(string text)
    {
        _error.Text = text;
        _error.Visible = text.Length > 0;
    }

    private LookupRow? ActiveRow() => _mode switch
    {
        Mode.Adding => _addRow,
        Mode.Editing or Mode.ConfirmingDelete => _rowById.GetValueOrDefault(_target),
        _ => null,
    };

    private void QueueRender()
    {
        if (_renderQueued)
            return;
        _renderQueued = true;
        Callable.From(Render).CallDeferred();
    }

    private void Render()
    {
        _renderQueued = false;

        foreach (var child in _rows.GetChildren())
        {
            _rows.RemoveChild(child);
            child.QueueFree();
        }
        _rowById.Clear();
        _addRow = null;

        if (_mode == Mode.Adding)
        {
            _addRow = AddRow();
            _addRow.ShowEditor(_draft, "New name");
        }

        var shown = _items.Where(i =>
            Matches(i.Id) || (i.Id == _target && _mode is Mode.Editing or Mode.ConfirmingDelete));
        foreach (var item in shown)
        {
            var row = AddRow();
            _rowById[item.Id] = row;
            ShowRow(row, item.Id);
            row.EditRequested += () => ChangeMode(Mode.Editing, item.Id, item.Name);
            row.DeleteRequested += () => ChangeMode(Mode.ConfirmingDelete, item.Id);
        }

        UpdateEmpty();

        if (_focusAfterRender is { } id && _rowById.TryGetValue(id, out var focused))
            focused.TakeFocusAfterLayout();
        _focusAfterRender = null;
    }

    private bool Matches(Guid id) =>
        _items.FirstOrDefault(i => i.Id == id)?.Name
            .Contains(_filter.Trim(), StringComparison.CurrentCultureIgnoreCase) ?? false;

    private void ShowRow(LookupRow row, Guid id)
    {
        var name = _items.FirstOrDefault(i => i.Id == id)?.Name ?? "";
        if (id == _target && _mode == Mode.Editing)
            row.ShowEditor(_draft, name);
        else if (id == _target && _mode == Mode.ConfirmingDelete)
            row.ShowDeleteConfirm(name);
        else
            row.ShowItem(name);
    }

    private void UpdateEmpty()
    {
        _empty.Text = _items.Count == 0 ? "Nothing here yet." : "No matches.";
        _empty.Visible = _rowById.Count == 0 && _addRow == null;
    }

    private LookupRow AddRow()
    {
        var row = RowScene.Instantiate<LookupRow>();
        _rows.AddChild(row);
        row.Submitted += Submit;
        row.DraftChanged += text => _draft = text;
        row.DeleteConfirmed += ConfirmDelete;
        row.Cancelled += () => ChangeMode(Mode.View);
        return row;
    }
}
