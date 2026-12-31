using System;
using Godot;

namespace mealy.Ui;

/// <summary>
/// Nav bar plus content area. Each nav button shows the content child with the same name.
/// Wide: rail on the left. Narrow: full-width bar at the bottom (D9). Width is logical (D11).
/// A click outside the focused control takes the focus off it.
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

    // Godot only moves the focus when the click lands on something focusable.
    public override void _Input(InputEvent e)
    {
        if (e is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
            return;
        var viewport = GetViewport();
        if (viewport.GuiGetFocusOwner() is not { } owner)
            return;
        var clicked = viewport.GuiGetHoveredControl();
        if (clicked == null || (clicked != owner && !owner.IsAncestorOf(clicked)))
            viewport.GuiReleaseFocus();
    }

    /// <summary>The shell <paramref name="node"/> sits in.</summary>
    public static Shell Of(Node node)
    {
        for (var parent = node.GetParent(); parent != null; parent = parent.GetParent())
        {
            if (parent is Shell shell)
                return shell;
        }

        throw new InvalidOperationException($"{node.Name} is not inside a Shell.");
    }

    /// <summary>Shows a screen as if its nav button was pressed, and returns it.</summary>
    public Control Navigate(string name)
    {
        _buttons.GetNode<Button>(name).ButtonPressed = true;
        return _content.GetNode<Control>(name);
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
