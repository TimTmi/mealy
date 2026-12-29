using System;
using Godot;
using mealy.Ingredients;

namespace mealy.Ui;

/// <summary>
/// One ingredient line in the dish editor: the ingredient (picked in the editor's checklist), the amount, its unit
/// and remove. The name gets a row of its own when the line is narrow.
/// </summary>
public partial class DishLine : BoxContainer
{
    private const float NarrowWidth = 420;

    private TextureRect _icon = null!;
    private Label _name = null!;
    private LineEdit _amount = null!;
    private Label _unit = null!;

    public event Action? RemoveRequested;
    public event Action? Submitted;
    public event Action? Cancelled;

    public Ingredient Ingredient { get; private set; } = null!;
    public string Amount => _amount.Text;

    public override void _Ready()
    {
        _icon = GetNode<TextureRect>("%Icon");
        _name = GetNode<Label>("%Name");
        _amount = GetNode<LineEdit>("%Amount");
        _unit = GetNode<Label>("%Unit");

        _amount.TextSubmitted += _ => Submitted?.Invoke();
        _amount.GuiInput += e =>
        {
            if (!e.IsActionPressed("ui_cancel"))
                return;
            _amount.AcceptEvent();
            Cancelled?.Invoke();
        };
        GetNode<Button>("%Remove").Pressed += () => RemoveRequested?.Invoke();

        Resized += () => Vertical = Size.X < NarrowWidth;
    }

    public void ShowLine(Ingredient ingredient, string amount)
    {
        Ingredient = ingredient;
        _name.Text = ingredient.Name;
        LookupStyle.ShowIcon(_icon, ingredient.Category.Icon, ingredient.Category.Color);
        _unit.Text = ingredient.Unit.Name;
        _amount.Text = amount;
    }

    public void FocusAmount()
    {
        _amount.GrabFocus();
        _amount.Edit();
    }
}
