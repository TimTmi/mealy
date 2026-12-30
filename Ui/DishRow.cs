using System;
using System.Linq;
using Godot;
using mealy.Dishes;

namespace mealy.Ui;

/// <summary>
/// Dish tile: icon, name and a favourite star; expanding opens its dropdown: rows of icon, label and value on the
/// right for its category and when it was last eaten, a divider, then its ingredients by ingredient category
/// (category icon, name, amount). Edited in the dish editor, not in place. Drawn in its category's colour and icon (D14).
/// </summary>
public partial class DishRow : InlineRow
{
    private Control _iconBox = null!;
    private TextureRect _icon = null!;
    private Label _name = null!;
    private Control _dropdown = null!;
    private Label _category = null!;
    private Label _eaten = null!;
    private GridContainer _amounts = null!;
    private Label _noIngredients = null!;
    private Label _count = null!;
    private Button _unpick = null!;
    private Button _favorite = null!;

    private static readonly Texture2D Star = GD.Load<Texture2D>("res://Icons/Star.svg");
    private static readonly Texture2D StarFilled = GD.Load<Texture2D>("res://Icons/StarFilled.svg");

    /// <summary>While picking: take one of this dish back out of what it was picked for.</summary>
    public event Action? UnpickRequested;

    /// <summary>The star was pressed: the dish should become a favourite, or stop being one.</summary>
    public event Action? FavoriteToggled;

    public override void _Ready()
    {
        _iconBox = GetNode<Control>("%IconBox");
        _icon = GetNode<TextureRect>("%Icon");
        _name = GetNode<Label>("%Name");
        _dropdown = GetNode<Control>("%Dropdown");
        _category = GetNode<Label>("%Category");
        _eaten = GetNode<Label>("%Eaten");
        _amounts = GetNode<GridContainer>("%Amounts");
        _noIngredients = GetNode<Label>("%NoIngredients");
        _count = GetNode<Label>("%Count");
        _unpick = GetNode<Button>("%Unpick");
        _unpick.Pressed += () => UnpickRequested?.Invoke();
        _favorite = GetNode<Button>("%Favorite");
        _favorite.Pressed += () => FavoriteToggled?.Invoke();
        base._Ready();
    }

    protected override Control Dropdown => _dropdown;

    /// <param name="lastEaten">Its latest plan date up to today; null if never planned (D19).</param>
    public void ShowItem(Dish dish, DateOnly? lastEaten)
    {
        SetMode(editing: false, confirming: false);
        _name.Text = dish.Name;
        _category.Text = dish.Category.Name;
        _eaten.Text = lastEaten is { } date ? PlanDates.Full(date) : "Never";
        ShowAmounts(dish);
        _favorite.Visible = true;
        _favorite.Icon = dish.IsFavorite ? StarFilled : Star;
        _favorite.ThemeTypeVariation = dish.IsFavorite ? "TileButtonAccent" : "TileButton";
        _favorite.TooltipText = dish.IsFavorite ? "Remove from favourites" : "Add to favourites";
        ShowStyle(dish);
    }

    /// <summary>While picking: how many times the dish was picked ("×2") and a minus to take one out; none hides both.</summary>
    public void ShowCount(int count)
    {
        if (count == 0 && _unpick.HasFocus())
            GrabFocus(); // the minus is about to hide
        _count.Text = $"×{count}";
        _count.Visible = _unpick.Visible = count > 0;
    }

    public void ShowDeleteConfirm(Dish dish)
    {
        SetMode(editing: false, confirming: true);
        if (_favorite.HasFocus())
            GrabFocus(); // about to hide
        _favorite.Visible = false;
        _name.Text = $"Delete “{dish.Name}”?";
        ShowStyle(dish);
    }

    // One row per ingredient, grouped by ingredient category (by name, then the ingredient's name; the dish keeps its
    // own order): the category's icon, the ingredient's name, then the amount right-aligned and muted.
    private void ShowAmounts(Dish dish)
    {
        foreach (var child in _amounts.GetChildren())
        {
            _amounts.RemoveChild(child);
            child.QueueFree();
        }

        var sorted = dish.Ingredients
            .OrderBy(i => i.Ingredient.Category.Name, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(i => i.Ingredient.Name, StringComparer.CurrentCultureIgnoreCase);
        foreach (var item in sorted)
        {
            var category = item.Ingredient.Category;
            // Kept visible without an icon: a hidden cell would shift the grid's columns.
            _amounts.AddChild(new TextureRect
            {
                Texture = LookupStyle.IconOf(category.Icon),
                SelfModulate = LookupStyle.ColorOf(category.Color) ?? Colors.White,
                CustomMinimumSize = new Vector2(16, 16),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                SizeFlagsVertical = SizeFlags.ShrinkCenter,
            });
            _amounts.AddChild(new Label
            {
                Text = item.Ingredient.Name,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            });
            _amounts.AddChild(new Label
            {
                Text = $"{AmountText.Format(item.Amount)} {item.Ingredient.Unit.Name}",
                ThemeTypeVariation = "MutedLabel",
                HorizontalAlignment = HorizontalAlignment.Right,
            });
        }

        _amounts.Visible = dish.Ingredients.Count > 0;
        _noIngredients.Visible = dish.Ingredients.Count == 0;
    }

    private void ShowStyle(Dish dish)
    {
        LookupStyle.Tint(this, dish.Category.Color);
        LookupStyle.ShowIcon(_iconBox, _icon, dish.Category.Icon, dish.Category.Color);
    }
}
