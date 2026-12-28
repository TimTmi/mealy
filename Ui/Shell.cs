using Godot;

namespace mealy.Ui;

/// <summary>
/// Nav bar plus content area. Each nav button shows the content child with the same name.
/// Wide: rail on the left. Narrow: full-width bar at the bottom (D9). Width is logical (D11).
/// </summary>
public partial class Shell : BoxContainer
{
    private const float NarrowWidth = 600;

    private Control _navBar = null!;
    private BoxContainer _buttons = null!;
    private Control _content = null!;

    public override void _Ready()
    {
        _navBar = GetNode<Control>("NavBar");
        _buttons = GetNode<BoxContainer>("NavBar/Buttons");
        _content = GetNode<Control>("Content");

        foreach (var node in _buttons.GetChildren())
        {
            var button = (Button)node;
            button.Toggled += pressed =>
            {
                if (pressed)
                    ShowScreen(button.Name);
            };
        }

        ShowScreen(((Button)_buttons.GetChild(0)).ButtonGroup.GetPressedButton().Name);

        Resized += UpdateLayout;
        UpdateLayout();
    }

    private void ShowScreen(StringName name)
    {
        var screen = _content.GetNode<Control>(name.ToString());
        foreach (var node in _content.GetChildren())
            ((Control)node).Visible = node == screen;
    }

    private void UpdateLayout()
    {
        var narrow = Size.X < NarrowWidth;
        Vertical = narrow;
        _buttons.Vertical = !narrow;
        MoveChild(_navBar, narrow ? -1 : 0);
        foreach (var node in _buttons.GetChildren())
            ((Control)node).SizeFlagsHorizontal = narrow ? SizeFlags.ExpandFill : SizeFlags.Fill;
    }
}
