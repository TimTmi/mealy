using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using mealy.Dishes;
using mealy.Plans;
using mealy.Repositories;

namespace mealy.Ui;

/// <summary>
/// Card that plans one day (D18): its meals, at most one per meal type and in meal type order, each with its
/// dishes. Save keeps the day (a day left without dishes deletes its plan); previous/next day save, then move.
/// Cancel drops what changed since the last save. <see cref="Closed"/> reports the day it ended on.
/// </summary>
public partial class DayEditor : PanelContainer
{
    private static readonly PackedScene MealScene = GD.Load<PackedScene>("res://Ui/MealEditor.tscn");

    private Button _title = null!;
    private Label _error = null!;
    private Label _notice = null!;
    private Container _meals = null!;
    private Label _empty = null!;
    private MenuButton _addMeal = null!;

    private IReadOnlyList<MealType> _types = [];
    private IReadOnlyList<Dish> _dishes = [];
    private List<MealDraft> _draft = [];
    private IReadOnlyDictionary<Guid, DateOnly> _lastEaten = new Dictionary<Guid, DateOnly>();
    private Guid? _planId;

    /// <summary>The day the editor is on, when it closes.</summary>
    public event Action<DateOnly>? Closed;

    /// <summary>Asks for the dish picker for a meal; dishes come back through <see cref="AddDish"/>.</summary>
    public event Action<MealDraft>? PickRequested;

    public DateOnly Date { get; private set; }

    private App App => (App)GetTree().CurrentScene;

    private IEnumerable<MealEditor> MealEditors =>
        _meals.GetChildren().OfType<MealEditor>().Where(m => !m.IsQueuedForDeletion());

    public override void _Ready()
    {
        _title = GetNode<Button>("%Title");
        _error = GetNode<Label>("%Error");
        _notice = GetNode<Label>("%Notice");
        _meals = GetNode<Container>("%Meals");
        _empty = GetNode<Label>("%Empty");
        _addMeal = GetNode<MenuButton>("%AddMeal");

        GetNode<Button>("%Save").Pressed += () =>
        {
            if (Save())
                Closed?.Invoke(Date);
        };
        GetNode<Button>("%Cancel").Pressed += Cancel;
        GetNode<Button>("%Previous").Pressed += () => MoveDay(-1);
        GetNode<Button>("%Next").Pressed += () => MoveDay(1);
        _addMeal.AboutToPopup += FillMealTypes;
        _addMeal.GetPopup().IdPressed += id => AddMeal(_types[(int)id]);
    }

    // Escape from anywhere in the editor; it has no text fields to swallow it.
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

    /// <summary>Opens <paramref name="date"/> with its saved plan, if any.</summary>
    public void Open(DateOnly date, IReadOnlyList<MealType> types, IReadOnlyList<Dish> dishes)
    {
        Load(date);
        Refresh(types, dishes);
        Callable.From(() => _addMeal.GrabFocus()).CallDeferred();
    }

    /// <summary>
    /// Picks up meal types and dishes changed elsewhere (renamed, restyled, reordered or deleted), keeping what
    /// was planned; a meal whose type, or a dish that, is gone is dropped. A day whose plan was cleared starts empty.
    /// </summary>
    public void Refresh(IReadOnlyList<MealType> types, IReadOnlyList<Dish> dishes)
    {
        if (_planId is { } plan && App.Plans.GetById(plan) == null)
            Load(Date);
        _types = types;
        _dishes = dishes;
        var typeById = types.ToDictionary(t => t.Id);
        var dishById = dishes.ToDictionary(d => d.Id);
        _draft = _draft.Where(m => typeById.ContainsKey(m.Type.Id)).OrderBy(m => Order(m.Type)).ToList();
        foreach (var meal in _draft)
        {
            meal.Type = typeById[meal.Type.Id];
            var kept = meal.Dishes
                .Where(d => dishById.ContainsKey(d.Dish.Id))
                .Select(d => new MealDish(dishById[d.Dish.Id], d.IsLeftover))
                .ToList();
            meal.Dishes.Clear();
            meal.Dishes.AddRange(kept);
        }

        _notice.Text = types.Count == 0 ? "To plan meals, first add a meal type in the Lists tab."
            : dishes.Count == 0 ? "To fill meals, first add some dishes in the Dishes tab."
            : "";
        _notice.Visible = _notice.Text.Length > 0;
        Render();
    }

    /// <summary>Whether <paramref name="meal"/> is still on the day.</summary>
    public bool Has(MealDraft meal) => _draft.Contains(meal);

    /// <summary>Adds a dish picked for <paramref name="meal"/>; a dish can be added more than once.</summary>
    public void AddDish(MealDraft meal, Guid dishId)
    {
        if (_dishes.FirstOrDefault(d => d.Id == dishId) is not { } dish)
            return;
        meal.Dishes.Add(new MealDish(dish));
        EditorOf(meal)?.ShowMeal(meal, _lastEaten);
    }

    /// <summary>Takes the last-added <paramref name="dishId"/> out of <paramref name="meal"/>.</summary>
    public void RemoveDish(MealDraft meal, Guid dishId)
    {
        var index = meal.Dishes.FindLastIndex(d => d.Dish.Id == dishId);
        if (index < 0)
            return;
        meal.Dishes.RemoveAt(index);
        EditorOf(meal)?.ShowMeal(meal, _lastEaten);
    }

    /// <summary>Back from the dish picker: focuses the meal's "Add dishes", or "Add meal" if it is gone.</summary>
    public void FocusMeal(MealDraft meal) =>
        Callable.From(() =>
        {
            if (EditorOf(meal) is { } editor)
                editor.FocusAddDishes();
            else
                _addMeal.GrabFocus();
        }).CallDeferred();

    private void Load(DateOnly date)
    {
        Date = date;
        _title.Text = PlanDates.Day(date);
        var plan = App.Plans.GetAll().FirstOrDefault(p => p.Date == date);
        _planId = plan?.Id;
        _draft = plan?.Meals.Select(m => new MealDraft(m.Id, m.Type, m.Dishes.ToList())).ToList() ?? [];
        SetError("");
    }

    private void Render()
    {
        _lastEaten = App.Dishes.LastEaten(PlanDates.Today);
        foreach (var child in MealEditors.ToList())
        {
            _meals.RemoveChild(child);
            child.QueueFree();
        }
        foreach (var meal in _draft)
            AddEditor(meal);
        UpdateMeals();
    }

    private MealEditor AddEditor(MealDraft meal)
    {
        var editor = MealScene.Instantiate<MealEditor>();
        _meals.AddChild(editor);
        _meals.MoveChild(editor, _addMeal.GetIndex()); // "Add meal" stays the last tile
        editor.ShowMeal(meal, _lastEaten);
        editor.PickRequested += () => PickRequested?.Invoke(meal);
        editor.RemoveRequested += () =>
        {
            _draft.Remove(meal);
            // Hidden, not removed: this runs inside the meal's own button signal.
            editor.Hide();
            editor.QueueFree();
            UpdateMeals();
            _addMeal.GrabFocus();
        };
        return editor;
    }

    // "Add meal" offers the types the day doesn't have yet (D18), coloured like their tiles.
    private void FillMealTypes()
    {
        var popup = _addMeal.GetPopup();
        popup.Clear();
        for (var index = 0; index < _types.Count; index++)
        {
            var type = _types[index];
            if (_draft.Any(m => m.Type.Id == type.Id))
                continue;
            if (LookupStyle.IconOf(type.Icon) is { } icon)
            {
                popup.AddIconItem(icon, type.Name, index);
                popup.SetItemIconModulate(popup.ItemCount - 1, LookupStyle.ColorOf(type.Color) ?? Colors.White);
            }
            else
                popup.AddItem(type.Name, index);
        }
    }

    // In meal type order; then straight to picking its dishes, since a meal without any isn't saved.
    private void AddMeal(MealType type)
    {
        var meal = new MealDraft(Guid.NewGuid(), type, []);
        var index = _draft.Count(m => Order(m.Type) < Order(type));
        _draft.Insert(index, meal);
        var editor = AddEditor(meal);
        _meals.MoveChild(editor, index);
        UpdateMeals();
        PickRequested?.Invoke(meal);
    }

    private void UpdateMeals()
    {
        var count = _draft.Count;
        _empty.Visible = count == 0;
        _addMeal.Disabled = count >= _types.Count;
        _addMeal.TooltipText = _types.Count == 0 ? "Add a meal type in the Lists tab first."
            : _addMeal.Disabled ? "Every meal type is on this day already."
            : "Add meal";
    }

    private bool Save()
    {
        // Meals without dishes are dropped; a day left with none has no plan (D18).
        var meals = _draft
            .Where(m => m.Dishes.Count > 0)
            .Select(m => new Meal(m.Id, m.Type, m.Dishes.ToList()))
            .ToList();
        try
        {
            if (meals.Count > 0)
            {
                var id = _planId ?? Guid.NewGuid();
                App.Plans.Upsert(new Plan(id, Date, meals));
                _planId = id;
            }
            else if (_planId is { } id)
            {
                App.Plans.Delete(id);
                _planId = null;
            }
        }
        catch (DuplicateEntityException)
        {
            SetError("This day was planned somewhere else meanwhile. Cancel and open it again.");
            return false;
        }

        return true;
    }

    private void MoveDay(int offset)
    {
        if (!Save())
            return;
        Load(Date.AddDays(offset));
        Render();
    }

    private void Cancel() => Closed?.Invoke(Date);

    private MealEditor? EditorOf(MealDraft meal) => MealEditors.FirstOrDefault(e => e.Meal == meal);

    private int Order(MealType type) => _types.ToList().FindIndex(t => t.Id == type.Id);

    private void SetError(string text)
    {
        _error.Text = text;
        _error.Visible = text.Length > 0;
    }
}
