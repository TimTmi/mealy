using System.Linq;
using Godot;
using mealy.Dishes;

namespace mealy.Ui;

/// <summary>
/// Dish tile: name, plus category, ingredient count and amounts while expanded. Edited in the dish editor, not in
/// place. Drawn in its category's colour and icon (D14).
/// </summary>
public partial class DishRow : InlineRow
{
    private TextureRect _icon = null!;
    private Label _name = null!;
    private Label _detail = null!;

    public override void _Ready()
    {
        _icon = GetNode<TextureRect>("%Icon");
        _name = GetNode<Label>("%Name");
        _detail = GetNode<Label>("%Detail");
        base._Ready();
    }

    protected override void ShowExpanded(bool expanded) => _detail.Visible = expanded;

    public void ShowItem(Dish dish)
    {
        SetMode(editing: false, confirming: false);
        _name.Text = dish.Name;
        var count = dish.Ingredients.Count switch
        {
            0 => "no ingredients",
            1 => "1 ingredient",
            var n => $"{n} ingredients",
        };
        _detail.Text = string.Join(
            "\n",
            dish.Ingredients
                .Select(i => $"{AmountText.Format(i.Amount)} {i.Ingredient.Unit.Name} {i.Ingredient.Name}")
                .Prepend($"{dish.Category.Name} · {count}"));
        ShowStyle(dish);
    }

    public void ShowDeleteConfirm(Dish dish)
    {
        SetMode(editing: false, confirming: true);
        _name.Text = $"Delete “{dish.Name}”?";
        ShowStyle(dish);
    }

    private void ShowStyle(Dish dish)
    {
        LookupStyle.Tint(this, dish.Category.Color);
        LookupStyle.ShowIcon(_icon, dish.Category.Icon, dish.Category.Color);
    }
}
