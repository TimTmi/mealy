using System.Linq;
using Godot;
using mealy.Dishes;
using mealy.Ingredients;
using mealy.Plans;

namespace mealy.Ui;

public partial class ListsTab : VBoxContainer
{
    private const float NarrowWidth = 600;

    private BoxContainer _body = null!;
    private FlowContainer _picker = null!;

    public override void _Ready()
    {
        _body = GetNode<BoxContainer>("Body");
        _picker = GetNode<FlowContainer>("Body/Picker");
        var lists = GetNode("Body/Lists").GetChildren().Cast<LookupList>().ToList();

        var app = (App)GetTree().CurrentScene;
        GetNode<LookupList>("Body/Lists/Units")
            .Bind(app.Units, (id, name) => new Unit(id, name), x => x.Name);
        GetNode<LookupList>("Body/Lists/IngredientCategories")
            .Bind(app.IngredientCategories, (id, name, color, icon) => new IngredientCategory(id, name, color, icon));
        GetNode<LookupList>("Body/Lists/DishCategories")
            .Bind(app.DishCategories, (id, name, color, icon) => new DishCategory(id, name, color, icon));
        GetNode<LookupList>("Body/Lists/MealTypes")
            .Bind(app.MealTypes, (id, name, color, icon) => new MealType(id, name, color, icon));

        var group = new ButtonGroup();
        foreach (var list in lists)
        {
            var chip = new Button
            {
                Text = list.Title,
                Icon = list.Icon,
                ToggleMode = true,
                ButtonGroup = group,
                Alignment = HorizontalAlignment.Left,
                ThemeTypeVariation = "Chip",
            };
            chip.Toggled += pressed =>
            {
                if (!pressed)
                    return;
                foreach (var other in lists)
                    other.Visible = other == list;
            };
            _picker.AddChild(chip);
        }
        ((Button)_picker.GetChild(0)).ButtonPressed = true;

        GetNode<LineEdit>("Search").TextChanged += text =>
        {
            foreach (var list in lists)
                list.Filter = text;
        };

        Resized += UpdateLayout;
        UpdateLayout();
    }

    private void UpdateLayout()
    {
        var narrow = Size.X < NarrowWidth;
        _body.Vertical = narrow;
        _picker.Vertical = !narrow;
    }
}
