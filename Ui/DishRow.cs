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
    private Control _iconBox = null!;
    private TextureRect _icon = null!;
    private Label _name = null!;
    private Label _detail = null!;
    private Label _count = null!;
    private Button _unpick = null!;

    /// <summary>While picking: take one of this dish back out of what it was picked for.</summary>
    public event System.Action? UnpickRequested;

    public override void _Ready()
    {
        _iconBox = GetNode<Control>("%IconBox");
        _icon = GetNode<TextureRect>("%Icon");
        _name = GetNode<Label>("%Name");
        _detail = GetNode<Label>("%Detail");
        _count = GetNode<Label>("%Count");
        _unpick = GetNode<Button>("%Unpick");
        _unpick.Pressed += () => UnpickRequested?.Invoke();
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
        _name.Text = $"Delete “{dish.Name}”?";
        ShowStyle(dish);
    }

    private void ShowStyle(Dish dish)
    {
        LookupStyle.Tint(this, dish.Category.Color);
        LookupStyle.ShowIcon(_iconBox, _icon, dish.Category.Icon, dish.Category.Color);
    }
}
