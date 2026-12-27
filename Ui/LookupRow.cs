using System;
using Godot;

namespace mealy.Ui;

/// <summary>Lookup tile: one name, renamed in place.</summary>
public partial class LookupRow : InlineRow
{
    private Label _name = null!;
    private LineEdit _editor = null!;

    public event Action<string>? Submitted;
    public event Action<string>? DraftChanged;

    protected override LineEdit NameField => _editor;

    public override void _Ready()
    {
        _name = GetNode<Label>("%Name");
        _editor = GetNode<LineEdit>("%Editor");
        base._Ready();
        _editor.TextChanged += text => DraftChanged?.Invoke(text);
    }

    protected override void Submit() => Submitted?.Invoke(_editor.Text);

    public void ShowItem(string name) => SetContent(editing: false, confirming: false, name);

    public void ShowDeleteConfirm(string name) => SetContent(editing: false, confirming: true, $"Delete “{name}”?");

    public void ShowEditor(string text, string placeholder)
    {
        SetContent(editing: true, confirming: false, "");
        _editor.PlaceholderText = placeholder;
        _editor.Text = text;
        _editor.CaretColumn = text.Length;
    }

    private void SetContent(bool editing, bool confirming, string label)
    {
        SetMode(editing, confirming);
        _name.Text = label;
        _name.Visible = !editing;
        _editor.Visible = editing;
    }
}
