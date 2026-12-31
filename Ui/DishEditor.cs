using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using mealy.Dishes;
using mealy.Ingredients;
using mealy.Repositories;

namespace mealy.Ui;

/// <summary>
/// Card that adds or edits one dish: name, category and ingredient lines (D16). Validates and saves it itself;
/// <see cref="Closed"/> reports the dish it was on and whether it saved.
/// </summary>
public partial class DishEditor : PanelContainer
{
    private const float NarrowWidth = 560;
    private static readonly PackedScene LineScene = GD.Load<PackedScene>("res://Ui/DishLine.tscn");

    private Button _title = null!;
    private Label _error = null!;
    private BoxContainer _top = null!;
    private LineEdit _name = null!;
    private OptionButton _category = null!;
    private Container _lines = null!;
    private MenuButton _addLine = null!;

    private IReadOnlyList<DishCategory> _categories = [];
    private IReadOnlyList<Ingredient> _ingredients = [];
    private List<Guid> _categoryIds = [];
    private Guid? _id;
    private readonly List<DishLine> _picked = [];

    /// <summary>The dish the editor was on (null for a new one that wasn't saved), and whether it saved.</summary>
    public event Action<Guid?, bool>? Closed;

    /// <summary>The dish being edited, null for a new one.</summary>
    public Guid? DishId => _id;

    private App App => (App)GetTree().CurrentScene;

    private IEnumerable<DishLine> Lines => _lines.GetChildren().Cast<DishLine>().Where(l => !l.IsQueuedForDeletion());

    public override void _Ready()
    {
        _title = GetNode<Button>("%Title");
        _error = GetNode<Label>("%Error");
        _top = GetNode<BoxContainer>("%Top");
        _name = GetNode<LineEdit>("%Name");
        _category = GetNode<OptionButton>("%Category");
        _lines = GetNode<Container>("%Lines");
        _addLine = GetNode<MenuButton>("%AddLine");

        GetNode<Button>("%Save").Pressed += Save;
        GetNode<Button>("%Cancel").Pressed += Cancel;
        var checklist = _addLine.GetPopup();
        checklist.HideOnCheckableItemSelection = false;
        checklist.SearchBarEnabled = true;
        checklist.SearchBarMinItemCount = 0;
        _addLine.AboutToPopup += FillChecklist;
        checklist.IdPressed += id => Toggle((int)id);
        checklist.PopupHide += FocusAfterPicking;
        _name.TextSubmitted += _ => Save();
        _name.GuiInput += e =>
        {
            if (!e.IsActionPressed("ui_cancel"))
                return;
            _name.AcceptEvent();
            Cancel();
        };

        Resized += () => _top.Vertical = Size.X < NarrowWidth;
    }

    // Escape from a button or picker; the text fields handle their own, since editing swallows it.
    public override void _UnhandledInput(InputEvent e)
    {
        if (!IsVisibleInTree() || !e.IsActionPressed("ui_cancel"))
            return;
        // Nothing focused counts too: a click beside the fields takes the focus off them.
        if (GetViewport().GuiGetFocusOwner() is { } owner && !IsAncestorOf(owner))
            return;
        GetViewport().SetInputAsHandled();
        Cancel();
    }

    /// <summary>Starts editing <paramref name="dish"/>, or a new dish in <paramref name="category"/>.</summary>
    public void Open(
        Dish? dish, Guid? category, IReadOnlyList<DishCategory> categories, IReadOnlyList<Ingredient> ingredients)
    {
        _id = dish?.Id;
        _title.Text = dish == null ? "New dish" : "Edit dish";
        SetError("");
        var draft = dish == null
            ? new DishDraft("", category, [])
            : new DishDraft(
                dish.Name,
                dish.Category.Id,
                dish.Ingredients.Select(i => (i.Ingredient.Id, AmountText.Format(i.Amount))).ToList());
        ShowDraft(draft, categories, ingredients);
        Callable.From(FocusName).CallDeferred();
    }

    /// <summary>Picks up categories and ingredients changed elsewhere, keeping what was typed.</summary>
    public void Refresh(IReadOnlyList<DishCategory> categories, IReadOnlyList<Ingredient> ingredients) =>
        ShowDraft(Draft(), categories, ingredients);

    private void ShowDraft(DishDraft draft, IReadOnlyList<DishCategory> categories, IReadOnlyList<Ingredient> ingredients)
    {
        _categories = categories;
        _ingredients = ingredients;
        _name.Text = draft.Name;
        _categoryIds = Picker.Fill(
            _category, categories.Select(c => (c.Id, c.Name, (IStyledLookup?)c)), draft.CategoryId, "Category");
        _addLine.Disabled = ingredients.Count == 0;
        _picked.Clear();
        _addLine.TooltipText = ingredients.Count == 0 ? "Add ingredients in the Ingredients tab first." : "";

        foreach (var line in _lines.GetChildren())
        {
            _lines.RemoveChild(line);
            line.QueueFree();
        }
        // A line whose ingredient was deleted elsewhere (only possible before saving) is dropped.
        foreach (var (id, amount) in draft.Lines)
        {
            if (ingredients.FirstOrDefault(i => i.Id == id) is { } ingredient)
                AddLine(ingredient, amount);
        }
    }

    private DishLine AddLine(Ingredient ingredient, string amount)
    {
        var line = LineScene.Instantiate<DishLine>();
        _lines.AddChild(line);
        line.ShowLine(ingredient, amount);
        line.Submitted += Save;
        line.Cancelled += Cancel;
        line.RemoveRequested += () =>
        {
            RemoveLine(line);
            _addLine.GrabFocus();
        };
        return line;
    }

    // Hidden, not removed: this may run inside the line's own button signal.
    private static void RemoveLine(DishLine line)
    {
        line.Hide();
        line.QueueFree();
    }

    // The checklist (D16): every ingredient, the dish's own ticked; it stays open while ticking, and each tick
    // adds or removes its line at once, so the same ingredient can't be on two lines.
    private void FillChecklist()
    {
        var checklist = _addLine.GetPopup();
        checklist.Clear();
        _picked.Clear();
        var onDish = Lines.Select(l => l.Ingredient.Id).ToHashSet();
        for (var index = 0; index < _ingredients.Count; index++)
        {
            var ingredient = _ingredients[index];
            if (LookupStyle.IconOf(ingredient.Category.Icon) is { } icon)
            {
                checklist.AddIconCheckItem(icon, ingredient.Name, index);
                checklist.SetItemIconModulate(index, LookupStyle.ColorOf(ingredient.Category.Color) ?? Colors.White);
            }
            else
                checklist.AddCheckItem(ingredient.Name, index);
            checklist.SetItemChecked(index, onDish.Contains(ingredient.Id));
        }
    }

    private void Toggle(int index)
    {
        var checklist = _addLine.GetPopup();
        var ingredient = _ingredients[index];
        var ticked = !checklist.IsItemChecked(index);
        checklist.SetItemChecked(index, ticked);
        if (ticked)
            _picked.Add(AddLine(ingredient, ""));
        else if (Lines.FirstOrDefault(l => l.Ingredient.Id == ingredient.Id) is { } line)
        {
            _picked.Remove(line);
            RemoveLine(line);
        }
    }

    // After picking: type the first new line's amount; nothing new, back to the button.
    private void FocusAfterPicking()
    {
        var first = _picked.FirstOrDefault(IsInstanceValid);
        _picked.Clear();
        if (first != null)
            Callable.From(first.FocusAmount).CallDeferred();
        else
            _addLine.GrabFocus();
    }

    private DishDraft Draft() => new(
        _name.Text,
        Picker.Picked(_category, _categoryIds),
        Lines.Select(l => (l.Ingredient.Id, l.Amount)).ToList());

    private void Save()
    {
        var name = _name.Text.Trim();
        if (name.Length == 0)
        {
            Fail("Enter a name.", FocusName);
            return;
        }

        if (_categories.FirstOrDefault(c => c.Id == Picker.Picked(_category, _categoryIds)) is not { } category)
        {
            Fail("Pick a category.", () => _category.GrabFocus());
            return;
        }

        var amounts = new List<IngredientAmount>();
        foreach (var line in Lines)
        {
            if (!AmountText.TryParse(line.Amount, out var amount))
            {
                Fail($"Enter an amount above 0 for “{line.Ingredient.Name}”.", line.FocusAmount);
                return;
            }

            amounts.Add(new IngredientAmount(line.Ingredient, amount));
        }

        var id = _id ?? Guid.NewGuid();
        // Starred on a tile, maybe while this was open (D19): read as stored, not as opened.
        var favorite = _id != null && App.Dishes.GetById(id)?.IsFavorite == true;
        try
        {
            App.Dishes.Upsert(new Dish(id, name, amounts, category, favorite));
        }
        catch (DuplicateEntityException)
        {
            Fail($"“{name}” already exists.", FocusName);
            return;
        }

        Closed?.Invoke(id, true);
    }

    private void Cancel() => Closed?.Invoke(_id, false);

    private void Fail(string error, Action focus)
    {
        SetError(error);
        focus();
    }

    private void SetError(string text)
    {
        _error.Text = text;
        _error.Visible = text.Length > 0;
    }

    private void FocusName()
    {
        _name.GrabFocus();
        _name.Edit();
    }
}
