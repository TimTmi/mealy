using System;
using Godot;

namespace mealy.Ui;

/// <summary>
/// Lookup tile: one name, renamed in place. A styled lookup (D14) is also tinted in its colour, shows its icon,
/// and edits both; the tile previews the colour while editing.
/// </summary>
public partial class LookupRow : InlineRow
{
    private TextureRect _icon = null!;
    private Label _name = null!;
    private Control _fields = null!;
    private LineEdit _editor = null!;
    private StylePicker _style = null!;
    private bool _styled;

    public event Action<LookupDraft>? Submitted;
    public event Action<LookupDraft>? DraftChanged;

    protected override LineEdit? NameField => _editor;

    public override void _Ready()
    {
        _icon = GetNode<TextureRect>("%Icon");
        _name = GetNode<Label>("%Name");
        _fields = GetNode<Control>("%Fields");
        _editor = GetNode<LineEdit>("%Editor");
        _style = GetNode<StylePicker>("%Style");
        base._Ready();
        _editor.TextChanged += _ => DraftChanged?.Invoke(Draft());
        _style.Changed += () =>
        {
            LookupStyle.Tint(this, _style.Color);
            DraftChanged?.Invoke(Draft());
        };
    }

    protected override void Submit() => Submitted?.Invoke(Draft());

    public void ShowItem(LookupDraft item) => SetContent(editing: false, confirming: false, item.Name, item);

    public void ShowDeleteConfirm(LookupDraft item) =>
        SetContent(editing: false, confirming: true, $"Delete “{item.Name}”?", item);

    public void ShowEditor(LookupDraft draft, string placeholder, bool styled)
    {
        SetContent(editing: true, confirming: false, "", draft);
        _editor.PlaceholderText = placeholder;
        _editor.Text = draft.Name;
        _editor.CaretColumn = draft.Name.Length;
        _styled = _style.Visible = styled;
        _style.Show(draft.Color, draft.Icon);
    }

    private void SetContent(bool editing, bool confirming, string label, LookupDraft item)
    {
        SetMode(editing, confirming);
        _name.Text = label;
        _name.Visible = !editing;
        LookupStyle.ShowIcon(_icon, item.Icon, item.Color);
        _icon.Visible &= !editing;
        _fields.Visible = editing;
        LookupStyle.Tint(this, item.Color);
    }

    private LookupDraft Draft() =>
        _styled ? new(_editor.Text, _style.Color, _style.Icon) : new(_editor.Text);
}
