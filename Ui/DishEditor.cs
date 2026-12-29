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
    private Button _addLine = null!;

    private IReadOnlyList<DishCategory> _categories = [];
    private IReadOnlyList<Ingredient> _ingredients = [];
    private List<Guid> _categoryIds = [];
    private Guid? _id;

    /// <summary>The dish the editor was on (null for a new one that wasn't saved), and whether it saved.</summary>
    public event Action<Guid?, bool>? Closed;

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
        _addLine = GetNode<Button>("%AddLine");

        GetNode<Button>("%Save").Pressed += Save;
        GetNode<Button>("%Cancel").Pressed += Cancel;
        _addLine.Pressed += () => AddLine(null, "").PickAfterLayout();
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
        if (GetViewport().GuiGetFocusOwner() is not { } owner || !IsAncestorOf(owner))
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
                dish.Ingredients.Select(i => ((Guid?)i.Ingredient.Id, AmountText.Format(i.Amount))).ToList());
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
        _addLine.TooltipText = ingredients.Count == 0 ? "Add ingredients in the Ingredients tab first." : "";

        foreach (var line in _lines.GetChildren())
        {
            _lines.RemoveChild(line);
            line.QueueFree();
        }
        foreach (var (ingredient, amount) in draft.Lines)
            AddLine(ingredient, amount);
    }

    private DishLine AddLine(Guid? ingredient, string amount)
    {
        var line = LineScene.Instantiate<DishLine>();
        _lines.AddChild(line);
        line.ShowLine(_ingredients, ingredient, amount);
        line.Submitted += Save;
        line.Cancelled += Cancel;
        line.RemoveRequested += () =>
        {
            // Hidden, not removed: this runs inside the line's own button signal.
            line.Hide();
            line.QueueFree();
            _addLine.GrabFocus();
        };
        return line;
    }

    private DishDraft Draft() => new(
        _name.Text,
        Picker.Picked(_category, _categoryIds),
        Lines.Select(l => (l.IngredientId, l.Amount)).ToList());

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
            if (_ingredients.FirstOrDefault(i => i.Id == line.IngredientId) is not { } ingredient)
            {
                Fail("Pick an ingredient on every line, or remove the line.", line.FocusIngredient);
                return;
            }

            if (amounts.Any(a => a.Ingredient.Id == ingredient.Id))
            {
                Fail($"“{ingredient.Name}” is listed twice.", line.FocusIngredient);
                return;
            }

            if (!AmountText.TryParse(line.Amount, out var amount))
            {
                Fail($"Enter an amount above 0 for “{ingredient.Name}”.", line.FocusAmount);
                return;
            }

            amounts.Add(new IngredientAmount(ingredient, amount));
        }

        var id = _id ?? Guid.NewGuid();
        try
        {
            App.Dishes.Upsert(new Dish(id, name, amounts, category));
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
