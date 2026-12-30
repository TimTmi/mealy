using System;
using Godot;

namespace mealy.Ui;

/// <summary>
/// A list item, drawn as a tile, that shows an item, edits it in place, or confirms its deletion. Expects
/// buttons with unique names %Edit, %Delete, %Confirm and %Cancel; subclasses own the item and editor content.
/// A row edited elsewhere (e.g. a dish, in its own editor) has no <see cref="NameField"/> and only raises
/// <see cref="EditRequested"/>.
/// The tile starts collapsed: Edit and Delete (unless it isn't <see cref="Editable"/>), whatever a subclass shows in
/// <see cref="ShowExpanded"/> and its dropdown stay hidden until the tile is expanded (<see cref="ExpandingRow"/>);
/// it doesn't expand or collapse while editing or confirming.
/// </summary>
public abstract partial class InlineRow : ExpandingRow
{
    private Button _edit = null!;
    private Button _delete = null!;
    private Button _confirm = null!;
    private Button _cancel = null!;

    public event Action? EditRequested;
    public event Action? DeleteRequested;
    public event Action? DeleteConfirmed;
    public event Action? Cancelled;

    private bool _editing;
    private bool _confirming;
    private Control? _returnFocus;

    /// <summary>The inline editor's name field: focused on edit, Enter saves, Escape cancels. None if edited elsewhere.</summary>
    protected virtual LineEdit? NameField => null;

    /// <summary>Whether the expanded tile shows Edit and Delete; a tile choosing items for something else (D18) doesn't.</summary>
    protected virtual bool Editable => true;

    protected override bool CanExpand => !_editing && !_confirming;

    /// <summary>Saves the inline editor; only called while editing in place.</summary>
    protected virtual void Submit() { }

    public override void _Ready()
    {
        _edit = GetNode<Button>("%Edit");
        _delete = GetNode<Button>("%Delete");
        _confirm = GetNode<Button>("%Confirm");
        _cancel = GetNode<Button>("%Cancel");

        _edit.Pressed += () => EditRequested?.Invoke();
        _delete.Pressed += () => DeleteRequested?.Invoke();
        _cancel.Pressed += () => Cancelled?.Invoke();
        _confirm.Pressed += () =>
        {
            if (_editing)
                Submit();
            else
                DeleteConfirmed?.Invoke();
        };
        if (NameField is { } nameField)
        {
            nameField.TextSubmitted += _ => Submit();
            nameField.GuiInput += e =>
            {
                if (!e.IsActionPressed("ui_cancel"))
                    return;
                nameField.AcceptEvent();
                Cancelled?.Invoke();
            };
        }

        _confirm.Visible = _cancel.Visible = false;
        base._Ready();
    }

    /// <summary>Focuses the editor, the cancel button, or the button that started the last action.</summary>
    public void TakeFocus()
    {
        if (_editing && NameField is { } nameField)
        {
            nameField.GrabFocus();
            nameField.Edit();
        }
        else if (_confirming)
            _cancel.GrabFocus();
        else if (Expanded && Editable)
            (_returnFocus ?? _edit).GrabFocus();
        else
            GrabFocus();
    }

    // For a row added this frame: it sits at y = 0 until containers sort, and the list's
    // ScrollContainer follows focus, so focusing it now would scroll the list to the top.
    public async void TakeFocusAfterLayout()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (IsInstanceValid(this) && IsInsideTree() && Visible)
            TakeFocus();
    }

    /// <summary>Switches the buttons; subclasses show their item or editor content to match.</summary>
    protected void SetMode(bool editing, bool confirming)
    {
        if (_editing && !editing)
            _returnFocus = _edit;
        else if (_confirming && !confirming)
            _returnFocus = _delete;

        _editing = editing;
        _confirming = confirming;
        _confirm.TooltipText = editing ? "Save" : "Delete";
        _confirm.Visible = _cancel.Visible = editing || confirming;
        UpdateExpanded();
    }

    protected sealed override void ExpandedChanged(bool expanded)
    {
        _edit.Visible = _delete.Visible = expanded && Editable;
        ShowExpanded(expanded);
    }

    /// <summary>Called whenever the buttons switch: true while viewing the item and expanded.</summary>
    protected virtual void ShowExpanded(bool expanded) { }
}
