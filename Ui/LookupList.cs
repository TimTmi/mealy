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

    private sealed record Item(Guid Id, string Name);

    private Label _error = null!;
    private Label _empty = null!;
    private InlineRows<LookupRow> _rows = null!;

    private Func<IReadOnlyList<Item>> _load = () => [];
    private Action<Guid, string> _save = (_, _) => { };
    private Action<Guid> _delete = _ => { };

    private IReadOnlyList<Item> _items = [];
    private string _filter = "";
    private string _draft = "";

    public override void _Ready()
    {
        var title = GetNode<Button>("Layout/Header/Title");
        title.Text = Title;
        title.Icon = Icon;
        var add = GetNode<Button>("Layout/Header/Add");
        add.Pressed += StartAdding;
        _error = GetNode<Label>("Layout/Error");
        _empty = GetNode<Label>("Layout/Empty");
        _rows = new InlineRows<LookupRow>(
            GetNode<VBoxContainer>("Layout/Scroll/Rows"), add, RowScene,
            ids: () => _items.Select(i => i.Id),
            matches: Matches,
            wire: Wire,
            show: ShowRow,
            modeChanged: () => SetError(""),
            rowsChanged: UpdateEmpty);
    }

    public void Bind<T>(IRepository<T> repository, Func<Guid, string, T> create, Func<T, string> nameOf)
        where T : IEntity
    {
        _load = () => repository.GetAll().Select(e => new Item(e.Id, nameOf(e))).ToList();
        _save = (id, name) => repository.Upsert(create(id, name));
        _delete = repository.Delete;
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
        _draft = _filter.Trim();
        _rows.ChangeMode(InlineMode.Adding);
    }

    private void Wire(LookupRow row, Guid? id)
    {
        row.Submitted += Submit;
        row.DraftChanged += text => _draft = text;
        row.DeleteConfirmed += ConfirmDelete;
        if (id is { } itemId)
        {
            row.EditRequested += () =>
            {
                _draft = NameOf(itemId);
                _rows.ChangeMode(InlineMode.Editing, itemId);
            };
        }
    }

    private void Submit(string text)
    {
        var name = text.Trim();
        if (name.Length == 0)
        {
            ShowSubmitError("Enter a name.");
            return;
        }

        var id = _rows.Mode == InlineMode.Adding ? Guid.NewGuid() : _rows.Target;
        try
        {
            _save(id, name);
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

    private string NameOf(Guid id) => _items.FirstOrDefault(i => i.Id == id)?.Name ?? "";

    private bool Matches(Guid id) =>
        _items.FirstOrDefault(i => i.Id == id)?.Name
            .Contains(_filter.Trim(), StringComparison.CurrentCultureIgnoreCase) ?? false;

    private void ShowRow(LookupRow row, Guid? id)
    {
        if (id is not { } itemId)
            row.ShowEditor(_draft, "New name");
        else if (itemId == _rows.Target && _rows.Mode == InlineMode.Editing)
            row.ShowEditor(_draft, NameOf(itemId));
        else if (itemId == _rows.Target && _rows.Mode == InlineMode.ConfirmingDelete)
            row.ShowDeleteConfirm(NameOf(itemId));
        else
            row.ShowItem(NameOf(itemId));
    }

    private void UpdateEmpty()
    {
        _empty.Text = _items.Count == 0 ? "Nothing here yet." : "No matches.";
        _empty.Visible = _rows.IsEmpty;
    }
}
