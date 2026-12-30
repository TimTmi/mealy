using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using mealy.Ingredients;

namespace mealy.Ui;

/// <summary>
/// Ingredient tile: name; expanding opens its dropdown with its category and unit (icon, label, value on the right); edits name, unit and category in place. Drawn in
/// its category's colour and icon (D14); while editing, in the picked category's.
/// </summary>
public partial class IngredientRow : InlineRow
{
    private Control _iconBox = null!;
    private TextureRect _icon = null!;
    private Control _view = null!;
    private Label _name = null!;
    private Control _dropdown = null!;
    private Label _categoryName = null!;
    private Label _unitName = null!;
    private Control _fields = null!;
    private LineEdit _nameEdit = null!;
    private OptionButton _unit = null!;
    private OptionButton _category = null!;

    private List<Guid> _unitIds = [];
    private List<Guid> _categoryIds = [];
    private IReadOnlyList<IngredientCategory> _categories = [];

    public event Action<IngredientDraft>? Submitted;
    public event Action<IngredientDraft>? DraftChanged;

    protected override LineEdit? NameField => _nameEdit;

    public override void _Ready()
    {
        _iconBox = GetNode<Control>("%IconBox");
        _icon = GetNode<TextureRect>("%Icon");
        _view = GetNode<Control>("%View");
        _name = GetNode<Label>("%Name");
        _dropdown = GetNode<Control>("%Dropdown");
        _categoryName = GetNode<Label>("%CategoryName");
        _unitName = GetNode<Label>("%UnitName");
        _fields = GetNode<Control>("%Fields");
        _nameEdit = GetNode<LineEdit>("%NameEdit");
        _unit = GetNode<OptionButton>("%Unit");
        _category = GetNode<OptionButton>("%Category");
        base._Ready();

        _nameEdit.TextChanged += _ => DraftChanged?.Invoke(Draft());
        _unit.ItemSelected += _ => DraftChanged?.Invoke(Draft());
        _category.ItemSelected += _ =>
        {
            ShowStyle(_categories.FirstOrDefault(c => c.Id == Picker.Picked(_category, _categoryIds)), icon: false);
            DraftChanged?.Invoke(Draft());
        };
    }

    protected override void Submit() => Submitted?.Invoke(Draft());

    protected override Control Dropdown => _dropdown;

    public void ShowItem(Ingredient ingredient)
    {
        SetContent(editing: false, confirming: false, ingredient.Name);
        _categoryName.Text = ingredient.Category.Name;
        _unitName.Text = ingredient.Unit.Name;
        ShowStyle(ingredient.Category, icon: true);
    }

    public void ShowDeleteConfirm(Ingredient ingredient)
    {
        SetContent(editing: false, confirming: true, $"Delete “{ingredient.Name}”?");
        ShowStyle(ingredient.Category, icon: true);
    }

    public void ShowEditor(
        IngredientDraft draft, string placeholder, IReadOnlyList<Unit> units, IReadOnlyList<IngredientCategory> categories)
    {
        SetContent(editing: true, confirming: false, "");
        _nameEdit.PlaceholderText = placeholder;
        _nameEdit.Text = draft.Name;
        _nameEdit.CaretColumn = draft.Name.Length;
        _unitIds = Picker.Fill(_unit, units.Select(u => (u.Id, u.Name)), draft.UnitId, "Unit");
        _categoryIds = Picker.Fill(_category, categories.Select(c => (c.Id, c.Name)), draft.CategoryId, "Category");
        _categories = categories;
        ShowStyle(categories.FirstOrDefault(c => c.Id == draft.CategoryId), icon: false);
    }

    private void ShowStyle(IngredientCategory? category, bool icon)
    {
        LookupStyle.Tint(this, category?.Color);
        LookupStyle.ShowIcon(_iconBox, _icon, icon ? category?.Icon : null, category?.Color);
    }

    private void SetContent(bool editing, bool confirming, string label)
    {
        SetMode(editing, confirming);
        _name.Text = label;
        _view.Visible = !editing;
        _fields.Visible = editing;
    }

    private IngredientDraft Draft() => new(_nameEdit.Text, Picker.Picked(_unit, _unitIds), Picker.Picked(_category, _categoryIds));
}
