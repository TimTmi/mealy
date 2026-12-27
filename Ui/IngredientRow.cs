using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using mealy.Ingredients;

namespace mealy.Ui;

/// <summary>Ingredient row: name with unit · category; edits name, unit and category in place.</summary>
public partial class IngredientRow : InlineRow
{
    // Below this row width the editor stacks the pickers under the name field (D9).
    private const float NarrowWidth = 560;

    private Control _view = null!;
    private Label _name = null!;
    private Label _detail = null!;
    private BoxContainer _fields = null!;
    private LineEdit _nameEdit = null!;
    private OptionButton _unit = null!;
    private OptionButton _category = null!;

    private List<Guid> _unitIds = [];
    private List<Guid> _categoryIds = [];

    public event Action<IngredientDraft>? Submitted;
    public event Action<IngredientDraft>? DraftChanged;

    protected override LineEdit NameField => _nameEdit;

    public override void _Ready()
    {
        _view = GetNode<Control>("View");
        _name = GetNode<Label>("View/Name");
        _detail = GetNode<Label>("View/Detail");
        _fields = GetNode<BoxContainer>("Fields");
        _nameEdit = GetNode<LineEdit>("Fields/Name");
        _unit = GetNode<OptionButton>("Fields/Pickers/Unit");
        _category = GetNode<OptionButton>("Fields/Pickers/Category");
        base._Ready();

        _nameEdit.TextChanged += _ => DraftChanged?.Invoke(Draft());
        _unit.ItemSelected += _ => DraftChanged?.Invoke(Draft());
        _category.ItemSelected += _ => DraftChanged?.Invoke(Draft());

        Resized += () => _fields.Vertical = Size.X < NarrowWidth;
    }

    protected override void Submit() => Submitted?.Invoke(Draft());

    public void ShowItem(Ingredient ingredient)
    {
        SetContent(editing: false, confirming: false, ingredient.Name);
        _detail.Text = $"{ingredient.Unit.Name} · {ingredient.Category.Name}";
        _detail.Show();
    }

    public void ShowDeleteConfirm(string name)
    {
        SetContent(editing: false, confirming: true, $"Delete “{name}”?");
        _detail.Hide();
    }

    public void ShowEditor(
        IngredientDraft draft, string placeholder, IReadOnlyList<Unit> units, IReadOnlyList<IngredientCategory> categories)
    {
        SetContent(editing: true, confirming: false, "");
        _nameEdit.PlaceholderText = placeholder;
        _nameEdit.Text = draft.Name;
        _nameEdit.CaretColumn = draft.Name.Length;
        _unitIds = Fill(_unit, units.Select(u => (u.Id, u.Name)), draft.UnitId, "Unit");
        _categoryIds = Fill(_category, categories.Select(c => (c.Id, c.Name)), draft.CategoryId, "Category");
    }

    private void SetContent(bool editing, bool confirming, string label)
    {
        SetMode(editing, confirming);
        _name.Text = label;
        _view.Visible = !editing;
        _fields.Visible = editing;
    }

    private IngredientDraft Draft() => new(_nameEdit.Text, Picked(_unit, _unitIds), Picked(_category, _categoryIds));

    private static Guid? Picked(OptionButton picker, List<Guid> ids) =>
        picker.Selected >= 0 ? ids[picker.Selected] : null;

    // Shows the placeholder while nothing is picked, e.g. a new ingredient or a deleted unit.
    private static List<Guid> Fill(
        OptionButton picker, IEnumerable<(Guid Id, string Name)> options, Guid? selected, string placeholder)
    {
        picker.Clear();
        var ids = new List<Guid>();
        foreach (var (id, name) in options)
        {
            picker.AddItem(name);
            ids.Add(id);
        }

        picker.Selected = selected is { } s ? ids.IndexOf(s) : -1;
        if (picker.Selected < 0)
            picker.Text = placeholder;
        picker.TooltipText = placeholder;
        return ids;
    }
}
