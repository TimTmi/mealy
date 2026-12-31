using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace mealy.Ui;

/// <summary>
/// The Plan home (design.md → Screens & navigation): one week from its first day (D23), one read-only block per day,
/// at most 4 across (4 × 2 when wide), centred vertically. The arrows beside the week's range move it; a day
/// block asks for the day editor. It opens on the current week.
/// </summary>
public partial class WeekView : PanelContainer
{
    private static readonly PackedScene DayScene = GD.Load<PackedScene>("res://Ui/DayBlock.tscn");

    private Button _title = null!;
    private Button _shopping = null!;
    private Control _noDishes = null!;
    private ScrollContainer _scroll = null!;
    private readonly List<DayBlock> _days = [];

    public event Action<DateOnly>? DayRequested;
    public event Action? DishesRequested;
    public event Action? ShoppingRequested;

    /// <summary>The first day of the week shown.</summary>
    public DateOnly Start { get; private set; } = PlanDates.Today; // its week, once loaded

    /// <summary>Whether today is in the week shown.</summary>
    public bool ShowsToday => Block(PlanDates.Today) != null;

    private App App => (App)GetTree().CurrentScene;

    public override void _Ready()
    {
        _title = GetNode<Button>("%Title");
        _shopping = GetNode<Button>("%Shopping");
        _shopping.Pressed += () => ShoppingRequested?.Invoke();
        _noDishes = GetNode<Control>("%NoDishes");
        _scroll = GetNode<ScrollContainer>("%Scroll");
        GetNode<Button>("%Previous").Pressed += () => ShowWeek(Start.AddDays(-7));
        GetNode<Button>("%Next").Pressed += () => ShowWeek(Start.AddDays(7));
        GetNode<Button>("%GoToDishes").Pressed += () => DishesRequested?.Invoke();

        var grid = GetNode<Container>("%Days");
        for (var i = 0; i < 7; i++)
        {
            var day = DayScene.Instantiate<DayBlock>();
            grid.AddChild(day);
            day.Pressed += () => DayRequested?.Invoke(day.Date);
            _days.Add(day);
        }
    }

    /// <summary>Reloads the week's plans and which day weeks start on; without any dishes it points to the Dishes tab.</summary>
    public void Reload(bool hasDishes)
    {
        _noDishes.Visible = !hasDishes;
        Start = PlanDates.Realign(Start, App.Settings.Get().WeekStart, PlanDates.Today);
        Render();
    }

    /// <summary>Shows the week <paramref name="date"/> is in.</summary>
    public void ShowWeek(DateOnly date)
    {
        Start = PlanDates.WeekStart(date, App.Settings.Get().WeekStart);
        Render();
    }

    /// <summary>Focuses a day of the week shown, once laid out, so the scroll follows it.</summary>
    public async void FocusDay(DateOnly date)
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (Block(date) is { } day && day.IsVisibleInTree())
            day.GrabFocus();
    }

    /// <summary>Scrolls today into view (it matters when the days stack in one column), once laid out.</summary>
    public async void ScrollToToday()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (Block(PlanDates.Today) is { } today && today.IsVisibleInTree())
            _scroll.EnsureControlVisible(today);
    }

    private DayBlock? Block(DateOnly date) => _days.FirstOrDefault(d => d.Date == date);

    private void Render()
    {
        _title.Text = PlanDates.Week(Start);
        var end = Start.AddDays(6);
        _shopping.Disabled = end < PlanDates.Today;
        _shopping.TooltipText = _shopping.Disabled ? "This week is over" : "";
        var plans = App.Plans.GetBetween(Start, end).ToDictionary(p => p.Date);
        for (var i = 0; i < _days.Count; i++)
        {
            var date = Start.AddDays(i);
            _days[i].ShowDay(date, plans.GetValueOrDefault(date));
        }
    }
}
