using System;
using System.IO;
using Godot;
using mealy.Repositories;
using mealy.Settings;

namespace mealy.Ui;

/// <summary>
/// The Settings screen (D23): what a new shopping list covers, the first day of the week, and clearing data. A setting
/// is saved as soon as it is changed. Clearing asks in place first and always makes a backup. The other screens
/// reload when they are shown, so they pick up both.
/// </summary>
public partial class SettingsTab : ScrollContainer
{
    private DaysChip _nextDays = null!;
    private Button _wholePlan = null!;
    private CheckBox _includeToday = null!;
    private Button _monday = null!;
    private Button _sunday = null!;
    private Control _confirm = null!;
    private Label _question = null!;
    private Button _clear = null!;
    private Button _keep = null!;
    private Label _done = null!;
    private Label _error = null!;
    private Button _openBackups = null!;

    private (ClearScope Scope, Button Button) _asked;

    private App App => (App)GetTree().CurrentScene;

    public override void _Ready()
    {
        _nextDays = GetNode<DaysChip>("%NextDays");
        _wholePlan = GetNode<Button>("%WholePlan");
        _includeToday = GetNode<CheckBox>("%IncludeToday");
        _monday = GetNode<Button>("%Monday");
        _sunday = GetNode<Button>("%Sunday");
        _confirm = GetNode<Control>("%Confirm");
        _question = GetNode<Label>("%Question");
        _clear = GetNode<Button>("%Clear");
        _keep = GetNode<Button>("%Keep");
        _done = GetNode<Label>("%Done");
        _error = GetNode<Label>("%Error");
        _openBackups = GetNode<Button>("%OpenBackups");

        _nextDays.Picked += () => Change(s => s with { ShoppingDays = _nextDays.Days, ShopsWholePlan = false });
        _wholePlan.Pressed += () => Change(s => s with { ShopsWholePlan = true });
        _includeToday.Toggled += on => Change(s => s with { IncludesToday = on });
        _monday.Pressed += () => Change(s => s with { WeekStart = DayOfWeek.Monday });
        _sunday.Pressed += () => Change(s => s with { WeekStart = DayOfWeek.Sunday });

        foreach (var scope in Enum.GetValues<ClearScope>())
        {
            var button = GetNode<Button>($"%Clear{scope}");
            button.Pressed += () => Ask(scope, button);
        }

        _clear.Pressed += Clear;
        _keep.Pressed += CloseQuestion;
        _openBackups.Pressed += OpenBackups;

        // Also fires when an ancestor is shown or hidden.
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
        var settings = App.Settings.Get();
        _nextDays.Days = settings.ShoppingDays;
        _includeToday.SetPressedNoSignal(settings.IncludesToday);
        ShowPicked(settings);
        _confirm.Hide();
        ShowResult();
    }

    private void Change(Func<UserSettings, UserSettings> change)
    {
        var settings = change(App.Settings.Get());
        App.Settings.Save(settings);
        ShowPicked(settings);
    }

    // The chips have no ButtonGroup: one is a panel, and pressing the picked one must not turn it off.
    private void ShowPicked(UserSettings settings)
    {
        _nextDays.ShowPressed(!settings.ShopsWholePlan);
        _wholePlan.SetPressedNoSignal(settings.ShopsWholePlan);
        _monday.SetPressedNoSignal(settings.WeekStart == DayOfWeek.Monday);
        _sunday.SetPressedNoSignal(settings.WeekStart == DayOfWeek.Sunday);
    }

    private void Ask(ClearScope scope, Button button)
    {
        const string shopping = "the shopping list with its ticks, changed amounts and added items";
        const string plan = $"every planned day with its meals, and {shopping}";
        const string dishes = $"all dishes, {plan}";
        const string ingredients = $"all ingredients, {dishes}";
        var (title, what) = scope switch
        {
            ClearScope.Shopping => ("shopping", shopping),
            ClearScope.Plan => ("the plan", plan),
            ClearScope.Dishes => ("dishes", dishes),
            ClearScope.Ingredients => ("ingredients", ingredients),
            _ => ("everything", $"all units, categories and meal types, {ingredients}"),
        };
        _asked = (scope, button);
        _question.Text = $"Clear {title}? This deletes {what}."
            + (scope == ClearScope.All
                ? " Only the default units, categories and meal types come back. Your settings stay."
                : "")
            + " A backup is saved first.";
        ShowResult();
        _confirm.Show();
        _keep.GrabFocus();
    }

    private void CloseQuestion()
    {
        _asked.Button.GrabFocus(); // the focused button is about to hide
        _confirm.Hide();
    }

    private void Clear()
    {
        CloseQuestion();
        try
        {
            ShowResult(done: $"Cleared. The backup is {App.Cleaner.Clear(_asked.Scope)}");
        }
        catch (Exception e)
        {
            GD.PushError($"Could not clear {_asked.Scope}: {e}");
            ShowResult(error: e is BackupFailedException
                ? $"Nothing was cleared. {e.Message}"
                : $"Nothing was cleared, something went wrong: {e.Message}");
        }
    }

    private void OpenBackups()
    {
        var error = OS.ShellOpen(App.Cleaner.BackupFolder);
        if (error != Error.Ok)
            ShowResult(error: $"The folder could not be opened ({error}): {App.Cleaner.BackupFolder}");
    }

    private void ShowResult(string done = "", string error = "")
    {
        _done.Text = done;
        _done.Visible = done.Length > 0;
        _error.Text = error;
        _error.Visible = error.Length > 0;
        _openBackups.Disabled = !Directory.Exists(App.Cleaner.BackupFolder);
        _openBackups.TooltipText = _openBackups.Disabled ? "No backups yet" : App.Cleaner.BackupFolder;
    }
}
