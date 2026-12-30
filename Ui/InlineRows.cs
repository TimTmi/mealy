using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace mealy.Ui;

/// <summary>
/// Mode state and rows of a list edited inline (add row on top, edit in place, delete confirm).
/// The host owns the items (<c>ids</c> in display order, <c>matches</c> filters them), the draft and the
/// saving; this owns which row shows what, and focus. <c>show</c> and <c>wire</c> get a null id for the add row.
/// Rows are rebuilt only when content changes (<see cref="QueueRender"/>, <see cref="Finish"/>), deferred,
/// never inside the sender's callback. Starting or ending an action switches only the rows involved.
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
            return; // the pending rebuild shows the new mode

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
            _addRow = AddRow(null);
            container.MoveChild(_addRow, 0);
            _addRow.TakeFocusAfterLayout();
        }
        else if (ActiveRow is { } row)
        {
            show(row, target);
            row.TakeFocus();
        }

        rowsChanged();

        // A row kept on screen only because it was being edited leaves with the next rebuild.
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
    /// Puts the rows in the order <c>ids</c> gives now and shows each again, without rebuilding them, so focus
    /// and expanded tiles stay (e.g. after moving an item, or when picked counts change).
    /// </summary>
    public void Refresh()
    {
        if (_renderQueued)
            return; // the pending rebuild orders them
        foreach (var old in container.GetChildren().OfType<TileHeading>())
        {
            container.RemoveChild(old);
            old.QueueFree();
        }

        var index = _addRow == null ? 0 : 1;
        string? last = null;
        foreach (var id in ids())
        {
            if (!_rowById.TryGetValue(id, out var row))
                continue;
            if (Heading(id, ref last) is { } title)
            {
                container.AddChild(title);
                container.MoveChild(title, index++);
            }
            container.MoveChild(row, index++);
            show(row, id);
        }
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

        foreach (var child in container.GetChildren())
        {
            container.RemoveChild(child);
            child.QueueFree();
        }
        _rowById.Clear();
        _addRow = null;

        var all = ids().ToList();
        var editing = Mode is InlineMode.Editing or InlineMode.ConfirmingDelete;
        if (editing && !all.Contains(Target))
            Mode = InlineMode.View; // the item is gone (e.g. reloaded)

        if (Mode == InlineMode.Adding)
            _addRow = AddRow(null);

        string? last = null;
        foreach (var id in all.Where(id => matches(id) || (id == Target && editing)))
        {
            if (Heading(id, ref last) is { } title)
                container.AddChild(title);
            _rowById[id] = AddRow(id);
        }

        rowsChanged();

        if (_focusAfterRender is { } focus && _rowById.TryGetValue(focus, out var focused))
            focused.TakeFocusAfterLayout();
        _focusAfterRender = null;
    }

    // A heading for the row of <paramref name="id"/> if it starts a new run; <paramref name="last"/> tracks the run.
    private TileHeading? Heading(Guid id, ref string? last)
    {
        var text = heading?.Invoke(id);
        var starts = text != null && text != last;
        last = text;
        return starts ? new TileHeading(text!) : null;
    }

    private TRow AddRow(Guid? id)
    {
        var row = rowScene.Instantiate<TRow>();
        container.AddChild(row);
        row.Cancelled += () => ChangeMode(InlineMode.View);
        if (id is { } itemId)
            row.DeleteRequested += () => ChangeMode(InlineMode.ConfirmingDelete, itemId);
        wire(row, id);
        show(row, id);
        return row;
    }
}
