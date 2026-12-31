using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using mealy.Ingredients;
using mealy.Shopping;

namespace mealy.Ui;

/// <summary>
/// Adds to the shopping list (D21): a button whose dropdown is a text field above all ingredients. Typing narrows them
/// down and offers the text itself too ("soap"); Enter takes the selected one. A picked ingredient asks for its amount
/// in place of the list. Adding closes the dropdown.
/// </summary>
public partial class ShoppingAdd : Button
{
    private const int Width = 360;
    private const int MinHeight = 240;
    private const int MaxHeight = 440;

    private PopupPanel _dropdown = null!;
    private Control _picking = null!;
    private LineEdit _text = null!;
    private ItemList _items = null!;
    private Control _entering = null!;
    private TextureRect _icon = null!;
    private Label _name = null!;
    private Label _onList = null!;
    private LineEdit _amount = null!;
    private Label _unit = null!;
    private Label _error = null!;

    private Vector2I _size;
    // What the dropdown lists, in its order; without an ingredient it is the typed text.
    private List<(Ingredient? Ingredient, string Text)> _choices = [];
    private Ingredient? _ingredient;

    public event Action<string>? ExtraAdded;
    public event Action<Ingredient, decimal>? IngredientAdded;

    /// <summary>What the dropdown offers.</summary>
    public IReadOnlyList<Ingredient> Ingredients { get; set; } = [];

    /// <summary>What the list already asks for of an ingredient; an added amount goes on top.</summary>
    public Func<Guid, decimal> OnList { get; set; } = _ => 0;

    public override void _Ready()
    {
        _dropdown = GetNode<PopupPanel>("%Dropdown");
        _picking = GetNode<Control>("%Picking");
        _text = GetNode<LineEdit>("%Text");
        _items = GetNode<ItemList>("%Items");
        _entering = GetNode<Control>("%Entering");
        _icon = GetNode<TextureRect>("%Icon");
        _name = GetNode<Label>("%Name");
        _onList = GetNode<Label>("%OnList");
        _amount = GetNode<LineEdit>("%Amount");
        _unit = GetNode<Label>("%Unit");
        _error = GetNode<Label>("%Error");

        Pressed += Open;

        _text.TextChanged += _ => ShowChoices();
        _text.TextSubmitted += _ =>
        {
            if (_items.GetSelectedItems() is [var index, ..])
                Take(index);
            else
                Focus(_text);
        };
        _text.GuiInput += e =>
        {
            if (!e.IsActionPressed("ui_down") || _choices.Count == 0)
                return;
            _text.AcceptEvent();
            // The first is already selected once something is typed.
            var index = _items.IsAnythingSelected() ? Math.Min(1, _choices.Count - 1) : 0;
            _items.GrabFocus();
            _items.Select(index);
            _items.EnsureCurrentIsVisible();
        };
        _items.ItemClicked += (index, _, button) =>
        {
            if (button == (long)MouseButton.Left)
                Take((int)index);
        };
        _items.ItemActivated += index => Take((int)index);

        _amount.TextChanged += _ => _error.Hide();
        _amount.TextSubmitted += _ => AddIngredient();
        GetNode<Button>("%Confirm").Pressed += AddIngredient;
        GetNode<Button>("%Back").Pressed += ShowPicking;
    }

    private void Open()
    {
        var view = GetViewportRect().Size;
        var below = view.Y - GlobalPosition.Y - Size.Y;
        _size = new Vector2I((int)Math.Min(Width, view.X), (int)Math.Clamp(below, MinHeight, MaxHeight));
        var position = GetScreenPosition() + new Vector2(0, Size.Y);

        _text.Clear();
        ShowChoices();
        _picking.Show();
        _entering.Hide();
        _dropdown.Popup(new Rect2I((Vector2I)position, _size));
        Focus(_text);
    }

    private void ShowChoices()
    {
        var text = _text.Text.Trim();
        _choices = IngredientSearch.Find(Ingredients, text).Select(i => ((Ingredient?)i, i.Name)).ToList();
        var best = _choices.FirstOrDefault().Ingredient;
        // An ingredient's exact name can't also be added as text.
        if (text.Length > 0 && (best == null || !IngredientSearch.IsNamed(best, text)))
        {
            var isLikeliest = best == null || !IngredientSearch.StartsWith(best, text);
            _choices.Insert(isLikeliest ? 0 : _choices.Count, (null, text));
        }

        _items.Clear();
        foreach (var (ingredient, name) in _choices)
        {
            var index = _items.AddItem(
                ingredient == null ? $"Add “{name}”" : name, LookupStyle.IconOf(ingredient?.Category.Icon));
            _items.SetItemIconModulate(index, LookupStyle.ColorOf(ingredient?.Category.Color) ?? Colors.White);
        }

        if (text.Length > 0)
            _items.Select(0); // what Enter takes
        _items.GetVScrollBar().Value = 0;
    }

    private void Take(int index)
    {
        var (ingredient, text) = _choices[index];
        if (ingredient != null)
        {
            ShowEntering(ingredient);
            return;
        }

        Close();
        ExtraAdded?.Invoke(text);
    }

    private void ShowEntering(Ingredient ingredient)
    {
        _ingredient = ingredient;
        LookupStyle.ShowIcon(_icon, ingredient.Category.Icon, ingredient.Category.Color);
        _name.Text = ingredient.Name;
        var onList = OnList(ingredient.Id);
        _onList.Visible = onList > 0;
        _onList.Text = $"Added to the {ShoppingText.Amount(onList, ingredient)} on the list";
        _unit.Text = ingredient.Unit.Name;
        _amount.Clear();
        _error.Hide();
        _picking.Hide();
        _entering.Show();
        _dropdown.Size = new Vector2I(_size.X, 0); // as low as its content
        Focus(_amount);
    }

    // The typed text is still there.
    private void ShowPicking()
    {
        _entering.Hide();
        _picking.Show();
        _dropdown.Size = _size;
        Focus(_text);
    }

    private void AddIngredient()
    {
        if (!AmountText.TryParse(_amount.Text, out var amount))
        {
            _error.Show();
            Focus(_amount);
            return;
        }

        Close();
        IngredientAdded?.Invoke(_ingredient!, amount);
    }

    // Back on the button, so Enter opens it for the next one.
    private void Close()
    {
        _dropdown.Hide();
        GrabFocus();
    }

    private static void Focus(LineEdit field)
    {
        field.GrabFocus();
        field.Edit();
    }
}
