using System;
using Godot;
using mealy.Shopping;

namespace mealy.Ui;

/// <summary>
/// One ingredient on the shopping list: a checkbox with its name, and the amount to buy. When only part of it was bought
/// (the plan grew, or the range moved on), it says how much, with a button to clear that. A click anywhere else on the
/// tile, or ui_accept while it is focused, ticks it.
/// </summary>
public partial class ShoppingRow : PanelContainer
{
    private Button _check = null!;
    private Label _amount = null!;
    private Label _bought = null!;
    private Button _clear = null!;

    public event Action<bool>? BoughtToggled;

    public Guid IngredientId { get; private set; }

    public override void _Ready()
    {
        _check = GetNode<Button>("%Check");
        _amount = GetNode<Label>("%Amount");
        _bought = GetNode<Label>("%Bought");
        _clear = GetNode<Button>("%Clear");
        _clear.Pressed += () =>
        {
            GrabFocus(); // the button is about to hide
            BoughtToggled?.Invoke(false);
        };
        FocusEntered += QueueRedraw;
        FocusExited += QueueRedraw;
    }

    public void ShowItem(ShoppingItem item)
    {
        IngredientId = item.Ingredient.Id;
        LookupStyle.Tint(this, item.Ingredient.Category.Color);
        _check.Text = item.Ingredient.Name;
        _check.SetPressedNoSignal(item.IsBought);
        var partly = !item.IsBought && item.Bought > 0;
        _amount.Text = ShoppingText.Amount(partly ? item.Remaining : item.Needed, item.Ingredient)
            + (partly ? " left" : "");
        _bought.Text = $"{AmountText.Format(item.Bought)} of {ShoppingText.Amount(item.Needed, item.Ingredient)} bought";
        _bought.Visible = _clear.Visible = partly;
        _amount.ThemeTypeVariation = item.IsBought ? "MutedLabel" : "";
    }

    // The checkbox only shows the state: it takes neither clicks nor focus.
    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
            GrabFocus();
        else if (!e.IsActionPressed("ui_accept"))
            return;

        AcceptEvent();
        BoughtToggled?.Invoke(!_check.ButtonPressed);
    }

    // A PanelContainer draws no focus style of its own.
    public override void _Draw()
    {
        if (HasFocus())
            DrawStyleBox(GetThemeStylebox("focus"), new Rect2(Vector2.Zero, Size));
    }
}
