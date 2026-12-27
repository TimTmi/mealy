using System;
using Godot;

namespace mealy.Ui;

public partial class LookupRow : HBoxContainer
{
    private Label _name = null!;
    private LineEdit _editor = null!;
    private Button _edit = null!;
    private Button _delete = null!;
    private Button _confirm = null!;
    private Button _cancel = null!;

    public event Action? EditRequested;
    public event Action? DeleteRequested;
    public event Action? DeleteConfirmed;
    public event Action<string>? Submitted;
    public event Action<string>? DraftChanged;
    public event Action? Cancelled;

    private bool _editing;
    private bool _confirming;
    private Control? _returnFocus;

    public override void _Ready()
    {
        _name = GetNode<Label>("Name");
        _editor = GetNode<LineEdit>("Editor");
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
                Submitted?.Invoke(_editor.Text);
            else
                DeleteConfirmed?.Invoke();
        };
        _editor.TextSubmitted += text => Submitted?.Invoke(text);
        _editor.TextChanged += text => DraftChanged?.Invoke(text);
        _editor.GuiInput += e =>
        {
            if (!e.IsActionPressed("ui_cancel"))
                return;
            _editor.AcceptEvent();
            Cancelled?.Invoke();
        };
    }

    public void ShowItem(string name) => SetMode(editing: false, confirming: false, name);

    public void ShowDeleteConfirm(string name)
    {
        SetMode(editing: false, confirming: true, $"Delete “{name}”?");
        _confirm.TooltipText = "Delete";
    }

    public void ShowEditor(string text, string placeholder)
    {
        SetMode(editing: true, confirming: false, "");
        _confirm.TooltipText = "Save";
        _editor.PlaceholderText = placeholder;
        _editor.Text = text;
        _editor.CaretColumn = text.Length;
    }

    /// <summary>Focuses the editor, the cancel button, or the button that started the last action.</summary>
    public void TakeFocus()
    {
        if (_editing)
        {
            _editor.GrabFocus();
            _editor.Edit();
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

    private void SetMode(bool editing, bool confirming, string label)
    {
        if (_editing && !editing)
            _returnFocus = _edit;
        else if (_confirming && !confirming)
            _returnFocus = _delete;

        _editing = editing;
        _confirming = confirming;
        _name.Text = label;
        _name.Visible = !editing;
        _editor.Visible = editing;
        _edit.Visible = _delete.Visible = !editing && !confirming;
        _confirm.Visible = _cancel.Visible = editing || confirming;
    }
}
