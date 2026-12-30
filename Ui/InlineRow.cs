using System;
using Godot;

namespace mealy.Ui;

/// <summary>
/// A list item, drawn as a tile, that shows an item, edits it in place, or confirms its deletion. Expects
/// buttons with unique names %Edit, %Delete, %Confirm and %Cancel; subclasses own the item and editor content.
/// A row edited elsewhere (e.g. a dish, in its own editor) has no <see cref="NameField"/> and only raises
/// <see cref="EditRequested"/>.
/// The tile starts collapsed: Edit and Delete (and whatever a subclass shows in <see cref="ShowExpanded"/>)
/// stay hidden until the tile is clicked (or focused and activated); again collapses it, as does clicking
/// outside the tile or moving focus out of it. A subclass's <see cref="Dropdown"/> (its extra info) opens with it:
/// a panel just below the tile, or above it when there's no room, floating over the tiles beneath. A tile that is <see cref="Picking"/> (choosing items for something
/// else) never expands: a click or ui_accept raises <see cref="Picked"/>.
/// </summary>
public abstract partial class InlineRow : PanelContainer
{
    private Button _edit = null!;
    private Button _delete = null!;
    private Button _confirm = null!;
    private Button _cancel = null!;

    public event Action? EditRequested;
    public event Action? DeleteRequested;
    public event Action? DeleteConfirmed;
    public event Action? Cancelled;
    public event Action? Picked;

    /// <summary>Whether a click or ui_accept picks the item instead of expanding the tile.</summary>
    public bool Picking { get; set; }

    private bool _editing;
    private bool _confirming;
    private bool _expanded;
    private Control? _returnFocus;
    private Control? _dropdown;

    // Tucked in under the tile, narrower than it, so it reads as the tile's own panel, not another tile in the grid.
    private const float DropdownGap = 2;
    private const float DropdownInset = 16;

    /// <summary>The inline editor's name field: focused on edit, Enter saves, Escape cancels. None if edited elsewhere.</summary>
    protected virtual LineEdit? NameField => null;

    /// <summary>
    /// The tile's info panel (a <c>TileDropdown</c> panel in its scene, <c>top_level</c> and hidden), shown below the
    /// tile while it's expanded; none by default. Read once, in <see cref="_Ready"/>: fetch its contents before.
    /// </summary>
    protected virtual Control? Dropdown => null;

    /// <summary>Saves the inline editor; only called while editing in place.</summary>
    protected virtual void Submit() { }

    public override void _Ready()
    {
        FocusMode = FocusModeEnum.All;
        FocusEntered += QueueRedraw;
        FocusExited += QueueRedraw;

        _edit = GetNode<Button>("%Edit");
        _delete = GetNode<Button>("%Delete");
        _confirm = GetNode<Button>("%Confirm");
        _cancel = GetNode<Button>("%Cancel");

        _edit.Pressed += () => EditRequested?.Invoke();
        _delete.Pressed += () => DeleteRequested?.Invoke();
        _cancel.Pressed += () => Cancelled?.Invoke();
        _confirm.Pressed += () =>
        {
            if (_editing)
                Submit();
            else
                DeleteConfirmed?.Invoke();
        };
        if (NameField is { } nameField)
        {
            nameField.TextSubmitted += _ => Submit();
            nameField.GuiInput += e =>
            {
                if (!e.IsActionPressed("ui_cancel"))
                    return;
                nameField.AcceptEvent();
                Cancelled?.Invoke();
            };
        }
        SetProcess(false); // only while a dropdown is open
        _dropdown = Dropdown;
        if (_dropdown is { } dropdown)
        {
            // Last child of the app (which carries the theme): drawn over every tile and clicked before them.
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

        ShowButtons();
    }

    // Follows the tile while open (scrolling, resizing); hidden while the tile is scrolled out of its list.
    public override void _Process(double delta)
    {
        if (_dropdown is not { } dropdown)
            return;
        var tile = GetGlobalRect();
        dropdown.Visible = IsVisibleInTree() && ListRect().Intersects(tile);
        if (!dropdown.Visible)
            return;

        // Height follows the content: asking for 0 gets its minimum.
        var width = tile.Size.X - 2 * DropdownInset;
        if (dropdown.Size.X != width || dropdown.Size.Y != dropdown.GetCombinedMinimumSize().Y)
            dropdown.Size = new Vector2(width, 0);
        var below = tile.End.Y + DropdownGap;
        var fits = below + dropdown.Size.Y <= GetViewport().GetVisibleRect().End.Y;
        dropdown.GlobalPosition = new Vector2(
            tile.Position.X + DropdownInset, fits ? below : tile.Position.Y - DropdownGap - dropdown.Size.Y);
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
        if (_editing || _confirming)
            return;

        if (e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
            GrabFocus();
        else if (!e.IsActionPressed("ui_accept"))
            return;

        AcceptEvent();
        if (Picking)
        {
            Picked?.Invoke();
            return;
        }

        _expanded = !_expanded;
        ShowButtons();
    }

    public override void _EnterTree() => GetViewport().GuiFocusChanged += OnFocusChanged;

    public override void _ExitTree() => GetViewport().GuiFocusChanged -= OnFocusChanged;

    // A click on nothing focusable doesn't move focus, so the tile lets go itself.
    public override void _Input(InputEvent e)
    {
        if (e is not InputEventMouseButton { Pressed: true } || _editing || _confirming)
            return;
        var mouse = GetGlobalMousePosition();
        if (GetGlobalRect().HasPoint(mouse) || (_dropdown is { Visible: true } open && open.GetGlobalRect().HasPoint(mouse)))
            return;

        Collapse();
        if (OwnsFocus())
            GetViewport().GuiReleaseFocus();
    }

    private void OnFocusChanged(Control owner)
    {
        if (owner != this && !IsAncestorOf(owner) && !_editing && !_confirming)
            Collapse();
    }

    private void Collapse()
    {
        if (!_expanded)
            return;
        _expanded = false;
        ShowButtons();
    }

    private bool OwnsFocus() => GetViewport().GuiGetFocusOwner() is { } owner && (owner == this || IsAncestorOf(owner));

    // A PanelContainer draws no focus style of its own.
    public override void _Draw()
    {
        if (HasFocus())
            DrawStyleBox(GetThemeStylebox("focus"), new Rect2(Vector2.Zero, Size));
    }

    /// <summary>Focuses the editor, the cancel button, or the button that started the last action.</summary>
    public void TakeFocus()
    {
        if (_editing && NameField is { } nameField)
        {
            nameField.GrabFocus();
            nameField.Edit();
        }
        else if (_confirming)
            _cancel.GrabFocus();
        else if (_expanded)
            (_returnFocus ?? _edit).GrabFocus();
        else
            GrabFocus();
    }

    // For a row added this frame: it sits at y = 0 until containers sort, and the list's
    // ScrollContainer follows focus, so focusing it now would scroll the list to the top.
    public async void TakeFocusAfterLayout()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (IsInstanceValid(this) && IsInsideTree() && Visible)
            TakeFocus();
    }

    /// <summary>Switches the buttons; subclasses show their item or editor content to match.</summary>
    protected void SetMode(bool editing, bool confirming)
    {
        if (_editing && !editing)
            _returnFocus = _edit;
        else if (_confirming && !confirming)
            _returnFocus = _delete;

        _editing = editing;
        _confirming = confirming;
        _confirm.TooltipText = editing ? "Save" : "Delete";
        ShowButtons();
    }

    /// <summary>Called whenever the buttons switch: true while viewing the item and expanded.</summary>
    protected virtual void ShowExpanded(bool expanded) { }

    private void ShowButtons()
    {
        var viewing = !_editing && !_confirming;
        _edit.Visible = _delete.Visible = viewing && _expanded;
        ShowExpanded(viewing && _expanded);
        if (_dropdown != null)
        {
            SetProcess(viewing && _expanded);
            if (viewing && _expanded)
                _Process(0);
            else
                _dropdown.Hide();
        }
        _confirm.Visible = _cancel.Visible = !viewing;
        MouseDefaultCursorShape = viewing ? CursorShape.PointingHand : CursorShape.Arrow;
    }
}
