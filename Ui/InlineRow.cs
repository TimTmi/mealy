using System;
using Godot;

namespace mealy.Ui;

/// <summary>
/// A list row that shows an item, edits it in place, or confirms its deletion. Expects child buttons
/// Edit, Delete, Confirm and Cancel; subclasses own the item and editor content.
/// </summary>
public abstract partial class InlineRow : HBoxContainer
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

    /// <summary>The editor's name field: focused on edit, Enter saves, Escape cancels.</summary>
    protected abstract LineEdit NameField { get; }

    protected abstract void Submit();

    public override void _Ready()
    {
        _edit = GetNode<Button>("Edit");
        _delete = GetNode<Button>("Delete");
        _confirm = GetNode<Button>("Confirm");
        _cancel = GetNode<Button>("Cancel");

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
        NameField.TextSubmitted += _ => Submit();
        NameField.GuiInput += e =>
        {
            if (!e.IsActionPressed("ui_cancel"))
                return;
            NameField.AcceptEvent();
            Cancelled?.Invoke();
        };
    }

    /// <summary>Focuses the editor, the cancel button, or the button that started the last action.</summary>
    public void TakeFocus()
    {
        if (_editing)
        {
            NameField.GrabFocus();
            NameField.Edit();
        }
        else if (_confirming)
            _cancel.GrabFocus();
        else
            (_returnFocus ?? _edit).GrabFocus();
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
        _edit.Visible = _delete.Visible = !editing && !confirming;
        _confirm.Visible = _cancel.Visible = editing || confirming;
        _confirm.TooltipText = editing ? "Save" : "Delete";
    }
}
