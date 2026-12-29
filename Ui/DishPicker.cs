using System;
using System.Linq;
using Godot;

namespace mealy.Ui;

/// <summary>
/// Picks dishes for one meal (D18): the Dishes tab's search, category chips and sort over its tiles, in picking
/// mode. Each tap adds the dish (again for a second helping); its tile then shows how many the meal has, with a
/// minus to take one out. The back arrow returns to the day.
/// </summary>
public partial class DishPicker : VBoxContainer
{
    private Button _title = null!;
    private Label _summary = null!;
    private DishesTab _dishes = null!;
    private Texture2D? _defaultIcon;

    public event Action<Guid>? Picked;
    public event Action<Guid>? Unpicked;
    public event Action? Done;

    public override void _Ready()
    {
        _title = GetNode<Button>("%Title");
        _defaultIcon = _title.Icon;
        _summary = GetNode<Label>("%Summary");
        _dishes = GetNode<DishesTab>("%Dishes");
        GetNode<Button>("%Back").Pressed += () => Done?.Invoke();
        _dishes.Picked += id => Picked?.Invoke(id);
        _dishes.Unpicked += id => Unpicked?.Invoke(id);
    }

    // Escape from a tile, chip or button; the search box keeps its own.
    public override void _UnhandledInput(InputEvent e)
    {
        if (!IsVisibleInTree() || !e.IsActionPressed("ui_cancel"))
            return;
        if (GetViewport().GuiGetFocusOwner() is not { } owner || !IsAncestorOf(owner))
            return;
        GetViewport().SetInputAsHandled();
        Done?.Invoke();
    }

    public void Open(MealDraft meal)
    {
        ShowMeal(meal);
        Callable.From(_dishes.FocusSearch).CallDeferred();
    }

    public void ShowMeal(MealDraft meal)
    {
        _title.Text = $"Add to {meal.Type.Name}";
        _title.Icon = LookupStyle.IconOf(meal.Type.Icon) ?? _defaultIcon;
        _summary.Text = meal.Dishes.Count switch
        {
            0 => "Tap a dish to add it, again to add it twice.",
            1 => "1 dish in this meal. Tap to add more, − to take one out.",
            var n => $"{n} dishes in this meal. Tap to add more, − to take one out.",
        };
        _dishes.PickedCounts = meal.Dishes.GroupBy(d => d.Dish.Id).ToDictionary(g => g.Key, g => g.Count());
    }
}
