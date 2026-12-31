using System;
using Godot;

namespace mealy.Ui;

/// <summary>
/// The Plan screen: the week view, swapped for the day editor when a day is opened, which is swapped for the
/// dish picker while picking a meal's dishes (D18). Reloads whenever it becomes visible.
/// </summary>
public partial class PlanTab : VBoxContainer
{
    private WeekView _week = null!;
    private DayEditor _editor = null!;
    private DishPicker _picker = null!;
    private MealDraft? _picking;

    private App App => (App)GetTree().CurrentScene;

    public override void _Ready()
    {
        _week = GetNode<WeekView>("Week");
        _editor = GetNode<DayEditor>("Editor");
        _picker = GetNode<DishPicker>("Picker");

        _week.DayRequested += OpenDay;
        _week.DishesRequested += GoToDishes;
        _week.ShoppingRequested += () => ((ShoppingTab)Shell.Of(this).Navigate("Shopping")).StartWeek(_week.Start);
        _editor.Closed += CloseDay;
        _editor.PickRequested += OpenPicker;
        _picker.Picked += id =>
        {
            if (_picking == null)
                return;
            _editor.AddDish(_picking, id);
            _picker.ShowMeal(_picking);
        };
        _picker.Unpicked += id =>
        {
            if (_picking == null)
                return;
            _editor.RemoveDish(_picking, id);
            _picker.ShowMeal(_picking);
        };
        _picker.Done += ClosePicker;

        // Also fires when an ancestor (the Plan screen) is shown or hidden.
        VisibilityChanged += () =>
        {
            if (IsVisibleInTree())
                Reload();
        };
        if (IsVisibleInTree())
            Reload();
    }

    private void Reload()
    {
        var dishes = App.Dishes.GetAll();
        _week.Reload(hasDishes: dishes.Count > 0);
        if (_week.Visible && _week.ShowsToday)
            _week.ScrollToToday();
        if (!_week.Visible)
            _editor.Refresh(App.MealTypes.GetAll(), dishes);
        if (_picker.Visible && _picking != null)
        {
            if (_editor.Has(_picking))
                _picker.ShowMeal(_picking);
            else
            {
                // Its day was cleared, or its meal type deleted.
                _picking = null;
                Show(_editor);
            }
        }
    }

    private void OpenDay(DateOnly date)
    {
        _editor.Open(date, App.MealTypes.GetAll(), App.Dishes.GetAll());
        Show(_editor);
    }

    private void CloseDay(DateOnly date)
    {
        Show(_week);
        _week.ShowWeek(date);
        _week.FocusDay(date);
    }

    private void OpenPicker(MealDraft meal)
    {
        _picking = meal;
        _picker.Open(meal);
        Show(_picker);
    }

    private void ClosePicker()
    {
        Show(_editor);
        if (_picking != null)
            _editor.FocusMeal(_picking);
        _picking = null;
    }

    private void GoToDishes()
    {
        if (Shell.Of(this).Navigate("Dishes") is TabContainer library)
            library.CurrentTab = library.GetNode<Control>("Dishes").GetIndex();
    }

    private void Show(Control screen)
    {
        _week.Visible = screen == _week;
        _editor.Visible = screen == _editor;
        _picker.Visible = screen == _picker;
    }
}
