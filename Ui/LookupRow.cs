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
        FocusAfterLayout(_cancel);
    }

    public void ShowEditor(string text, string placeholder)
    {
        SetMode(editing: true, confirming: false, "");
        _confirm.TooltipText = "Save";
        _editor.PlaceholderText = placeholder;
        _editor.Text = text;
        _editor.CaretColumn = text.Length;
        FocusAfterLayout(_editor);
    }

    // Rows are rebuilt on every change, and the list's ScrollContainer follows focus. A row
    // added this frame still sits at y = 0 until containers sort, so focusing it now would
    // scroll the list to the top. Wait one frame so it scrolls to the row's real position.
    private async void FocusAfterLayout(Control control)
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInstanceValid(this) || !IsInsideTree() || !control.Visible)
            return;
        control.GrabFocus();
        if (control == _editor)
            _editor.Edit();
    }

    private void SetMode(bool editing, bool confirming, string label)
    {
        _editing = editing;
        _name.Text = label;
        _name.Visible = !editing;
        _editor.Visible = editing;
        _edit.Visible = _delete.Visible = !editing && !confirming;
        _confirm.Visible = _cancel.Visible = editing || confirming;
    }
}
