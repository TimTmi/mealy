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
    private string _errorText = "";
    private bool _renderQueued;

    public override void _Ready()
    {
        var title = GetNode<Button>("Layout/Header/Title");
        title.Text = Title;
        title.Icon = Icon;
        GetNode<Button>("Layout/Header/Add").Pressed += StartAdding;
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

    private void StartAdding() => SetMode(Mode.Adding, Guid.Empty, _filter.Trim());

    private void SetMode(Mode mode, Guid target = default, string draft = "", string error = "")
    {
        _mode = mode;
        _target = target;
        _draft = draft;
        _errorText = error;
        QueueRender();
    }

    private void Submit(string text)
    {
        var name = text.Trim();
        if (name.Length == 0)
        {
            SetMode(_mode, _target, text, "Enter a name.");
            return;
        }

        try
        {
            _save(_mode == Mode.Adding ? Guid.NewGuid() : _target, name);
        }
        catch (DuplicateEntityException)
        {
            SetMode(_mode, _target, text, $"“{name}” already exists.");
            return;
        }

        _items = _load();
        SetMode(Mode.View);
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
            SetMode(Mode.View, error: $"Can't delete “{name}”: some {UsedBy} still use it.");
            return;
        }

        _items = _load();
        SetMode(Mode.View);
    }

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

        _error.Text = _errorText;
        _error.Visible = _errorText.Length > 0;

        if (_mode == Mode.Adding)
            AddRow().ShowEditor(_draft, "New name");

        var shown = _items.Where(i =>
            i.Name.Contains(_filter.Trim(), StringComparison.CurrentCultureIgnoreCase)
            || (i.Id == _target && _mode is Mode.Editing or Mode.ConfirmingDelete));
        foreach (var item in shown)
        {
            var row = AddRow();
            if (item.Id == _target && _mode == Mode.Editing)
                row.ShowEditor(_draft, item.Name);
            else if (item.Id == _target && _mode == Mode.ConfirmingDelete)
                row.ShowDeleteConfirm(item.Name);
            else
                row.ShowItem(item.Name);

            row.EditRequested += () => SetMode(Mode.Editing, item.Id, item.Name);
            row.DeleteRequested += () => SetMode(Mode.ConfirmingDelete, item.Id);
        }

        _empty.Text = _items.Count == 0 ? "Nothing here yet." : "No matches.";
        _empty.Visible = _rows.GetChildCount() == 0;
    }

    private LookupRow AddRow()
    {
        var row = RowScene.Instantiate<LookupRow>();
        _rows.AddChild(row);
        row.Submitted += Submit;
        row.DraftChanged += text => _draft = text;
        row.DeleteConfirmed += ConfirmDelete;
        row.Cancelled += () => SetMode(Mode.View);
        return row;
    }
}
