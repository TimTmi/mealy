using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace mealy.Ui;

/// <summary>
/// Mode state and rows of a list edited inline (add row on top, edit in place, delete confirm).
/// The host owns the items (<c>ids</c> in display order, <c>matches</c> filters them), the draft and the
/// saving; this owns which row shows what, and focus. <c>show</c> and <c>wire</c> get a null id for the add row.
/// Rows are added and removed only when content changes (<see cref="QueueRender"/>, <see cref="Finish"/>), deferred,
/// never inside the sender's callback; the row of an item still listed is kept and shown again, since creating rows
/// is slow on a phone. So <c>wire</c> runs once per row, and <c>show</c> must set everything that can change.
/// Starting or ending an action switches only the rows involved.
/// With <c>heading</c>, a <see cref="TileHeading"/> goes before the first shown row of each run of rows with the
/// same heading (null: none).
/// </summary>
public sealed class InlineRows<TRow>(
    Container container,
    Button add,
    PackedScene rowScene,
    Func<IEnumerable<Guid>> ids,
    Func<Guid, bool> matches,
    Action<TRow, Guid?> wire,
    Action<TRow, Guid?> show,
    Action modeChanged,
    Action rowsChanged,
    Func<Guid, string?>? heading = null)
    where TRow : InlineRow
{
    private readonly Dictionary<Guid, TRow> _rowById = [];
    private TRow? _addRow;
    private bool _renderQueued;
    private Guid? _focusAfterRender;

    public InlineMode Mode { get; private set; }
    public Guid Target { get; private set; }
    public bool IsEmpty => _rowById.Count == 0 && _addRow == null;

    public TRow? ActiveRow => Mode switch
    {
        InlineMode.Adding => _addRow,
        InlineMode.Editing or InlineMode.ConfirmingDelete => _rowById.GetValueOrDefault(Target),
        _ => null,
    };

    // Starting or ending an action only switches the rows involved, which are already laid
    // out, so focus can move to them at once. The host sets its draft before calling.
    public void ChangeMode(InlineMode mode, Guid target = default)
    {
        var previous = ActiveRow;
        var previousTarget = Target;
        var wasAdding = Mode == InlineMode.Adding;
        Mode = mode;
        Target = target;
        modeChanged();
        if (_renderQueued)
            return; // the pending render shows the new mode

        if (wasAdding && _addRow != null)
        {
            // Hidden, not removed: this may run inside the row's own signal.
            _addRow.Hide();
            _addRow.QueueFree();
            _addRow = null;
            if (mode == InlineMode.View)
                add.GrabFocus();
        }
        else if (previous != null)
        {
            show(previous, previousTarget);
            if (mode == InlineMode.View)
                previous.TakeFocus();
        }

        if (mode == InlineMode.Adding)
        {
            ShowAddRow();
            _addRow!.TakeFocusAfterLayout();
        }
        else if (ActiveRow is { } row)
        {
            show(row, target);
            row.TakeFocus();
        }

        rowsChanged();

        // A row kept on screen only because it was being edited leaves with the next render.
        if (previous != null && !wasAdding && !matches(previousTarget))
            QueueRender();
    }

    /// <summary>Ends the action after the content changed (saved, deleted), focusing <paramref name="focus"/>.</summary>
    public void Finish(Guid? focus = null)
    {
        Mode = InlineMode.View;
        _focusAfterRender = focus;
        QueueRender();
    }

    /// <summary>
    /// Puts the rows in the order <c>ids</c> gives now and shows each again, without adding or removing any
    /// (e.g. after moving an item, or when picked counts change).
    /// </summary>
    public void Refresh()
    {
        if (!_renderQueued) // else the pending render does it
            Arrange(ids().Where(_rowById.ContainsKey).ToList());
    }

    public void QueueRender()
    {
        if (_renderQueued)
            return;
        _renderQueued = true;
        Callable.From(Render).CallDeferred();
    }

    private void Render()
    {
        _renderQueued = false;

        if (_addRow != null)
            Remove(_addRow);
        _addRow = null;

        var all = ids().ToList();
        var editing = Mode is InlineMode.Editing or InlineMode.ConfirmingDelete;
        if (editing && !all.Contains(Target))
            Mode = InlineMode.View; // the item is gone (e.g. reloaded)

        var shown = all.Where(id => matches(id) || (id == Target && editing)).ToList();
        foreach (var id in _rowById.Keys.Except(shown).ToList())
        {
            Remove(_rowById[id]);
            _rowById.Remove(id);
        }

        foreach (var id in shown.Where(id => !_rowById.ContainsKey(id)))
            _rowById[id] = AddRow(id);

        if (Mode == InlineMode.Adding)
            ShowAddRow();
        Arrange(shown);

        rowsChanged();

        if (_focusAfterRender is { } focus && _rowById.TryGetValue(focus, out var focused))
            focused.TakeFocusAfterLayout();
        _focusAfterRender = null;
    }

    // Puts the rows of these items in this order, after the add row and under fresh headings, and shows each.
    private void Arrange(IReadOnlyList<Guid> order)
    {
        foreach (var old in container.GetChildren().OfType<TileHeading>())
            Remove(old);

        var index = _addRow == null ? 0 : 1;
        string? last = null;
        foreach (var id in order)
        {
            if (Heading(id, ref last) is { } title)
            {
                container.AddChild(title);
                container.MoveChild(title, index++);
            }

            var row = _rowById[id];
            container.MoveChild(row, index++);
            show(row, id);
        }
    }

    private void Remove(Node child)
    {
        container.RemoveChild(child);
        child.QueueFree();
    }

    // A heading for the row of <paramref name="id"/> if it starts a new run; <paramref name="last"/> tracks the run.
    private TileHeading? Heading(Guid id, ref string? last)
    {
        var text = heading?.Invoke(id);
        var starts = text != null && text != last;
        last = text;
        return starts ? new TileHeading(text!) : null;
    }

    private void ShowAddRow()
    {
        _addRow = AddRow(null);
        container.MoveChild(_addRow, 0);
        show(_addRow, null);
    }

    private TRow AddRow(Guid? id)
    {
        var row = rowScene.Instantiate<TRow>();
        container.AddChild(row);
        row.Cancelled += () => ChangeMode(InlineMode.View);
        if (id is { } itemId)
            row.DeleteRequested += () => ChangeMode(InlineMode.ConfirmingDelete, itemId);
        wire(row, id);
        return row;
    }
}
