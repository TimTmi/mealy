using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using mealy.Ingredients;

namespace mealy.Ui;

/// <summary>
/// One ingredient line in the dish editor: a searchable ingredient picker, the amount, its unit and remove.
/// The picker gets a row of its own when the line is narrow.
/// </summary>
public partial class DishLine : BoxContainer
{
    private const float NarrowWidth = 420;

    private OptionButton _ingredient = null!;
    private LineEdit _amount = null!;
    private Label _unit = null!;

    private IReadOnlyList<Ingredient> _ingredients = [];
    private List<Guid> _ids = [];

    public event Action? RemoveRequested;
    public event Action? Submitted;
    public event Action? Cancelled;

    public Guid? IngredientId => Picker.Picked(_ingredient, _ids);
    public string Amount => _amount.Text;

    public override void _Ready()
    {
        _ingredient = GetNode<OptionButton>("%Ingredient");
        _amount = GetNode<LineEdit>("%Amount");
        _unit = GetNode<Label>("%Unit");

        var popup = _ingredient.GetPopup();
        popup.SearchBarEnabled = true;
        popup.SearchBarMinItemCount = 0;
        _ingredient.ItemSelected += _ => ShowUnit();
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

    public void ShowLine(IReadOnlyList<Ingredient> ingredients, Guid? ingredient, string amount)
    {
        _ingredients = ingredients;
        _ids = Picker.Fill(
            _ingredient, ingredients.Select(i => (i.Id, i.Name, (IStyledLookup?)i.Category)), ingredient, "Ingredient");
        _amount.Text = amount;
        ShowUnit();
    }

    public void FocusIngredient() => _ingredient.GrabFocus();

    public void FocusAmount()
    {
        _amount.GrabFocus();
        _amount.Edit();
    }

    /// <summary>For a line added this frame: focus and open the picker once it is laid out.</summary>
    public async void PickAfterLayout()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (!IsInstanceValid(this) || !IsVisibleInTree())
            return;
        _ingredient.GrabFocus();
        _ingredient.ShowPopup();
    }

    private void ShowUnit() =>
        _unit.Text = _ingredients.FirstOrDefault(i => i.Id == IngredientId)?.Unit.Name ?? "";
}
