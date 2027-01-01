using System;
using Godot;
using mealy.Dishes;

namespace mealy.Ui;

/// <summary>
/// Dish tile: icon, name and a favourite star; expanding opens its dropdown (<see cref="DishDetails"/>). Edited in the
/// dish editor, not in place. Drawn in its category's colour and icon (D14). While <see cref="Picking"/> it has no Edit
/// or Delete: it shows how many times the dish was picked ("×2"), and expanded, a plus to pick one more and (once
/// picked) a minus to take one out.
/// </summary>
public partial class DishRow : InlineRow
{
    private Control _iconBox = null!;
    private TextureRect _icon = null!;
    private Label _name = null!;
    private Control _dropdown = null!;
    private DishDetails _details = null!;
    private Label _count = null!;
    private Button _pick = null!;
    private Button _unpick = null!;
    private Button _favorite = null!;

    private static readonly Texture2D Star = GD.Load<Texture2D>("res://Icons/Star.svg");
    private static readonly Texture2D StarFilled = GD.Load<Texture2D>("res://Icons/StarFilled.svg");

    private Dish? _dish;
    private DateOnly? _lastEaten;
    private int _picked;
    private bool _expanded;

    /// <summary>While picking: pick the dish once more.</summary>
    public event Action? PickRequested;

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
        _details = GetNode<DishDetails>("%Details");
        _count = GetNode<Label>("%Count");
        _pick = GetNode<Button>("%Pick");
        _pick.Pressed += () => PickRequested?.Invoke();
        _unpick = GetNode<Button>("%Unpick");
        _unpick.Pressed += () => UnpickRequested?.Invoke();
        _favorite = GetNode<Button>("%Favorite");
        _favorite.Pressed += () => FavoriteToggled?.Invoke();
        base._Ready();
    }

    protected override Control Dropdown => _dropdown;

    /// <summary>Choosing dishes for a meal (D18) rather than managing them. Set before the tile is shown.</summary>
    public bool Picking { get; set; }

    protected override bool Editable => !Picking;

    protected override void ShowExpanded(bool expanded)
    {
        _expanded = expanded;
        if (expanded && _dish != null)
            _details.ShowDish(_dish, _lastEaten); // only now: a row per ingredient is slow to build for every tile
        ShowPickButtons();
    }

    /// <param name="lastEaten">Its latest plan date up to today; null if never planned (D19).</param>
    public void ShowItem(Dish dish, DateOnly? lastEaten)
    {
        _dish = dish;
        _lastEaten = lastEaten;
        SetMode(editing: false, confirming: false); // fills the details if expanded
        _name.Text = dish.Name;
        _favorite.Visible = true;
        _favorite.Icon = dish.IsFavorite ? StarFilled : Star;
        _favorite.ThemeTypeVariation = dish.IsFavorite ? "TileButtonAccent" : "TileButton";
        _favorite.TooltipText = dish.IsFavorite ? "Remove from favourites" : "Add to favourites";
        ShowStyle(dish);
    }

    /// <summary>While picking: how many times the dish was picked ("×2"); none hides it, and the minus.</summary>
    public void ShowCount(int count)
    {
        _picked = count;
        _count.Text = $"×{count}";
        _count.Visible = count > 0;
        ShowPickButtons();
    }

    // Plus and minus only while expanded, like Edit and Delete in the library.
    private void ShowPickButtons()
    {
        var open = Picking && _expanded;
        if (open && _picked == 0 && _unpick.HasFocus())
            _pick.GrabFocus(); // the minus is about to hide
        _pick.Visible = open;
        _unpick.Visible = open && _picked > 0;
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

    private void ShowStyle(Dish dish)
    {
        LookupStyle.Tint(this, dish.Category.Color);
        LookupStyle.ShowIcon(_iconBox, _icon, dish.Category.Icon, dish.Category.Color);
    }
}
