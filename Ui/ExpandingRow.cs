using Godot;

namespace mealy.Ui;

/// <summary>
/// A focusable row that a click (or ui_accept while focused) expands; again collapses it, as does clicking outside
/// it or moving focus out of it. A subclass's <see cref="Dropdown"/> (its extra info) opens with it: a panel just
/// below the row, or above it when there's no room, floating over what's beneath (D19). The tiles of
/// <see cref="InlineRow"/> are built on it, and so are the day editor's dish lines (<see cref="MealDishLine"/>).
/// </summary>
public abstract partial class ExpandingRow : PanelContainer
{
    private bool _expanded;
    private Control? _dropdown;

    // Tucked in under the row, narrower than it, so it reads as the row's own panel, not another tile in the grid.
    private const float DropdownGap = 2;
    private const float DropdownInset = 16;

    /// <summary>
    /// The row's info panel (a <c>TileDropdown</c> panel in its scene, <c>top_level</c> and hidden), shown below the
    /// row while it's expanded; none by default. Read once, in <see cref="_Ready"/>: fetch its contents before.
    /// </summary>
    protected virtual Control? Dropdown => null;

    /// <summary>Whether the row expands and collapses now; while it can't, it keeps its state (an inline row editing in place).</summary>
    protected virtual bool CanExpand => true;

    protected bool Expanded => _expanded;

    /// <summary>Called whenever the row may have expanded or collapsed: true while it can expand and is expanded.</summary>
    protected virtual void ExpandedChanged(bool expanded) { }

    public override void _Ready()
    {
        FocusMode = FocusModeEnum.All;
        FocusEntered += QueueRedraw;
        FocusExited += QueueRedraw;

        SetProcess(false); // only while a dropdown is open
        _dropdown = Dropdown;
        if (_dropdown is { } dropdown)
        {
            // Last child of the app (which carries the theme): drawn over every row and clicked before them.
            dropdown.TopLevel = true;
            dropdown.Hide();
            TreeExiting += dropdown.QueueFree;
            Callable.From(() =>
            {
                if (!IsInsideTree() || dropdown.IsQueuedForDeletion())
                    return;
                dropdown.GetParent().RemoveChild(dropdown);
                GetTree().CurrentScene.AddChild(dropdown);
            }).CallDeferred();
        }

        UpdateExpanded();
    }

    // Follows the row while open (scrolling, resizing); hidden while the row is scrolled out of its list.
    public override void _Process(double delta)
    {
        if (_dropdown is not { } dropdown)
            return;
        var row = GetGlobalRect();
        dropdown.Visible = IsVisibleInTree() && ListRect().Intersects(row);
        if (!dropdown.Visible)
            return;

        // Height follows the content: asking for 0 gets its minimum.
        var width = row.Size.X - 2 * DropdownInset;
        if (dropdown.Size.X != width || dropdown.Size.Y != dropdown.GetCombinedMinimumSize().Y)
            dropdown.Size = new Vector2(width, 0);
        var below = row.End.Y + DropdownGap;
        var fits = below + dropdown.Size.Y <= GetViewport().GetVisibleRect().End.Y;
        dropdown.GlobalPosition = new Vector2(
            row.Position.X + DropdownInset, fits ? below : row.Position.Y - DropdownGap - dropdown.Size.Y);
    }

    private Rect2 ListRect()
    {
        for (var node = GetParent(); node != null; node = node.GetParent())
        {
            if (node is ScrollContainer scroll)
                return scroll.GetGlobalRect();
        }

        return GetViewport().GetVisibleRect();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (!CanExpand)
            return;

        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
            GrabFocus();
        else if (!e.IsActionPressed("ui_accept"))
            return;

        AcceptEvent();
        _expanded = !_expanded;
        UpdateExpanded();
    }

    public override void _EnterTree() => GetViewport().GuiFocusChanged += OnFocusChanged;

    public override void _ExitTree() => GetViewport().GuiFocusChanged -= OnFocusChanged;

    // A click on nothing focusable doesn't move focus, so the row lets go itself.
    public override void _Input(InputEvent e)
    {
        if (e is not InputEventMouseButton { Pressed: true } || !CanExpand)
            return;
        var mouse = GetGlobalMousePosition();
        if (GetGlobalRect().HasPoint(mouse) || (_dropdown is { Visible: true } open && open.GetGlobalRect().HasPoint(mouse)))
            return;

        Collapse();
        if (GetViewport().GuiGetFocusOwner() is { } owner && (owner == this || IsAncestorOf(owner)))
            GetViewport().GuiReleaseFocus();
    }

    private void OnFocusChanged(Control owner)
    {
        if (owner != this && !IsAncestorOf(owner) && CanExpand)
            Collapse();
    }

    private void Collapse()
    {
        if (!_expanded)
            return;
        _expanded = false;
        UpdateExpanded();
    }

    // A PanelContainer draws no focus style of its own.
    public override void _Draw()
    {
        if (HasFocus())
            DrawStyleBox(GetThemeStylebox("focus"), new Rect2(Vector2.Zero, Size));
    }

    /// <summary>Shows the row expanded or collapsed, as its state and <see cref="CanExpand"/> say.</summary>
    protected void UpdateExpanded()
    {
        var open = CanExpand && _expanded;
        ExpandedChanged(open);
        if (_dropdown != null)
        {
            SetProcess(open);
            if (open)
                _Process(0);
            else
                _dropdown.Hide();
        }
        MouseDefaultCursorShape = CanExpand ? CursorShape.PointingHand : CursorShape.Arrow;
    }
}
