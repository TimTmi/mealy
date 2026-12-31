using System;
using Godot;
using mealy.Shopping;

namespace mealy.Ui;

/// <summary>
/// One item on the shopping list: a checkbox with its name, and for an ingredient the amount to buy. When only part of
/// it was bought it says how much, with a button to clear that; when the user changed it, it says what the plan needs.
/// A click anywhere else on the tile, or ui_accept while it is focused, ticks it. The pencil turns the tile into a
/// field for the amount. A removed item is crossed out and can only be restored.
/// </summary>
public partial class ShoppingRow : PanelContainer
{
    private Control _view = null!;
    private Button _check = null!;
    private Label _removed = null!;
    private Label _amount = null!;
    private Label _bought = null!;
    private Label _plan = null!;
    private Button _clear = null!;
    private Button _edit = null!;
    private Button _remove = null!;
    private Button _restore = null!;

    private Control _editing = null!;
    private Label _name = null!;
    private LineEdit _field = null!;
    private Label _unit = null!;
    private Button _usePlan = null!;
    private Label _error = null!;

    private ShoppingItem? _item;

    public event Action<bool>? BoughtToggled;
    public event Action<decimal>? AmountEntered;
    public event Action<bool>? RemovedToggled;

    public string ItemName => _check.Text;

    public override void _Ready()
    {
        _view = GetNode<Control>("%View");
        _check = GetNode<Button>("%Check");
        _removed = GetNode<Label>("%Removed");
        _amount = GetNode<Label>("%Amount");
        _bought = GetNode<Label>("%Bought");
        _plan = GetNode<Label>("%Plan");
        _clear = GetNode<Button>("%Clear");
        _edit = GetNode<Button>("%Edit");
        _remove = GetNode<Button>("%Remove");
        _restore = GetNode<Button>("%Restore");
        _editing = GetNode<Control>("%Editing");
        _name = GetNode<Label>("%Name");
        _field = GetNode<LineEdit>("%Field");
        _unit = GetNode<Label>("%Unit");
        _usePlan = GetNode<Button>("%UsePlan");
        _error = GetNode<Label>("%Error");

        // Each ends with its button hidden, so the tile takes the focus.
        _clear.Pressed += () => Finish(() => BoughtToggled?.Invoke(false));
        _remove.Pressed += () => Finish(() => RemovedToggled?.Invoke(true));
        _restore.Pressed += () => Finish(() => RemovedToggled?.Invoke(false));
        GetNode<Button>("%RemoveEdited").Pressed += () => Finish(() => RemovedToggled?.Invoke(true));
        _usePlan.Pressed += () => Finish(() => AmountEntered?.Invoke(_item!.Planned));
        GetNode<Button>("%Cancel").Pressed += () => Finish();
        GetNode<Button>("%Confirm").Pressed += Confirm;
        _edit.Pressed += StartEditing;

        _field.TextSubmitted += _ => Confirm();
        _field.GuiInput += e =>
        {
            if (!e.IsActionPressed("ui_cancel"))
                return;
            _field.AcceptEvent();
            Finish();
        };

        FocusEntered += QueueRedraw;
        FocusExited += QueueRedraw;
    }

    public void ShowItem(ShoppingItem item)
    {
        _item = item;
        var ingredient = item.Ingredient;
        LookupStyle.Tint(this, ingredient.Category.Color);
        ShowState(ingredient.Name, item.IsBought, item.IsRemoved);

        var partly = !item.IsBought && item.Bought > 0 && !item.IsRemoved;
        _amount.Text = ShoppingText.Amount(partly ? item.Remaining : item.Needed, ingredient) + (partly ? " left" : "");
        _amount.ThemeTypeVariation = item.IsBought || item.IsRemoved ? "MutedLabel" : "";
        _bought.Text = $"{AmountText.Format(item.Bought)} of {ShoppingText.Amount(item.Needed, ingredient)} bought";
        _bought.Visible = _clear.Visible = partly;
        _plan.Text = ShoppingText.PlanNote(item);
        _plan.Visible = _plan.Text.Length > 0;
        _edit.Visible = !item.IsRemoved;
    }

    public void ShowExtra(ShoppingExtra extra)
    {
        ShowState(extra.Name, extra.IsBought, extra.IsRemoved);
        _amount.Hide();
        _remove.Visible = !extra.IsRemoved;
    }

    private void ShowState(string name, bool isBought, bool isRemoved)
    {
        _check.Text = _removed.Text = name;
        _check.SetPressedNoSignal(isBought);
        _check.Visible = !isRemoved;
        _removed.Visible = _restore.Visible = isRemoved;
        MouseDefaultCursorShape = isRemoved ? CursorShape.Arrow : CursorShape.PointingHand;
    }

    private void StartEditing()
    {
        var item = _item!;
        _name.Text = item.Ingredient.Name;
        _unit.Text = item.Ingredient.Unit.Name;
        _field.Text = AmountText.Format(item.Needed);
        _usePlan.Visible = item.Edit != null && item.Planned > 0;
        _usePlan.TooltipText = $"Back to the plan's {ShoppingText.Amount(item.Planned, item.Ingredient)}";
        _error.Hide();
        _view.Hide();
        _editing.Show();
        FocusField();
    }

    private void Confirm()
    {
        if (AmountText.TryParse(_field.Text, out var amount))
        {
            Finish(() => AmountEntered?.Invoke(amount));
            return;
        }

        _error.Show();
        FocusField();
    }

    private void FocusField()
    {
        _field.GrabFocus();
        _field.Edit();
    }

    // Back to the plain tile, focused, before the change is reported.
    private void Finish(Action? report = null)
    {
        GrabFocus();
        _editing.Hide();
        _view.Show();
        report?.Invoke();
    }

    // The checkbox only shows the state: it takes neither clicks nor focus.
    public override void _GuiInput(InputEvent e)
    {
        if (_editing.Visible)
        {
            // Escape on one of the buttons; the field handles its own.
            if (e.IsActionPressed("ui_cancel"))
            {
                AcceptEvent();
                Finish();
            }
            return;
        }

        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
            GrabFocus();
        else if (!e.IsActionPressed("ui_accept"))
            return;

        AcceptEvent();
        if (_check.Visible)
            BoughtToggled?.Invoke(!_check.ButtonPressed);
    }

    // A PanelContainer draws no focus style of its own.
    public override void _Draw()
    {
        if (HasFocus())
            DrawStyleBox(GetThemeStylebox("focus"), new Rect2(Vector2.Zero, Size));
    }
}
