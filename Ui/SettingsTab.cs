using System;
using Godot;
using mealy.Repositories;
using mealy.Settings;

namespace mealy.Ui;

/// <summary>
/// The Settings screen (D23): what a new shopping list covers, the first day of the week, copying all data to another
/// device through the clipboard (D24), and clearing data. A setting is saved as soon as it is changed. Clearing and
/// pasting ask in place first. The other screens reload when they are shown, so they pick up
/// changes; pasting restarts the whole scene.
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
    private Button _confirmed = null!;
    private Button _keep = null!;
    private Label _done = null!;
    private Label _error = null!;

    private (Button Button, Action Confirmed) _asked;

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
        _confirmed = GetNode<Button>("%Confirmed");
        _keep = GetNode<Button>("%Keep");
        _done = GetNode<Label>("%Done");
        _error = GetNode<Label>("%Error");

        _nextDays.Picked += () => Change(s => s with { ShoppingDays = _nextDays.Days, ShopsWholePlan = false });
        _wholePlan.Pressed += () => Change(s => s with { ShopsWholePlan = true });
        _includeToday.Toggled += on => Change(s => s with { IncludesToday = on });
        _monday.Pressed += () => Change(s => s with { WeekStart = DayOfWeek.Monday });
        _sunday.Pressed += () => Change(s => s with { WeekStart = DayOfWeek.Sunday });

        foreach (var scope in Enum.GetValues<ClearScope>())
        {
            var button = GetNode<Button>($"%Clear{scope}");
            button.Pressed += () => AskToClear(scope, button);
        }

        GetNode<Button>("%Copy").Pressed += Copy;
        var paste = GetNode<Button>("%Paste");
        paste.Pressed += () => Ask(
            paste,
            "Replace everything in Mealy with the copied data? All dishes, plans, lists and settings on this device go.",
            "Replace",
            Paste);

        _confirmed.Pressed += () =>
        {
            CloseQuestion();
            _asked.Confirmed();
        };
        _keep.Pressed += CloseQuestion;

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

    private void AskToClear(ClearScope scope, Button button)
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
        Ask(
            button,
            $"Clear {title}? This deletes {what}."
            + (scope == ClearScope.All
                ? " Only the default units, categories and meal types come back. Your settings stay."
                : ""),
            "Clear",
            () => Clear(scope));
    }

    private void Ask(Button button, string question, string confirm, Action confirmed)
    {
        _asked = (button, confirmed);
        _question.Text = question;
        _confirmed.Text = confirm;
        ShowResult();
        _confirm.Show();
        _keep.GrabFocus();
    }

    private void CloseQuestion()
    {
        _asked.Button.GrabFocus(); // the focused button is about to hide
        _confirm.Hide();
    }

    private void Copy()
    {
        _confirm.Hide();
        DisplayServer.ClipboardSet(App.Cleaner.CopyAsText());
        ShowResult(done: "Copied. Send the text to the other device, copy it there and press Paste in Mealy's settings.");
    }

    private void Paste()
    {
        try
        {
            App.Cleaner.Replace(DisplayServer.ClipboardGet());
        }
        catch (Exception e)
        {
            GD.PushError($"Could not replace the data: {e}");
            ShowResult(error: $"Nothing was replaced. {e.Message}");
            return;
        }

        // Starts over on the new data, so no open editor can save an old draft into it. Deferred: this runs in a
        // signal of a button that goes away.
        GetTree().CallDeferred(SceneTree.MethodName.ReloadCurrentScene);
    }

    private void Clear(ClearScope scope)
    {
        try
        {
            App.Cleaner.Clear(scope);
            ShowResult(done: "Cleared.");
        }
        catch (Exception e)
        {
            GD.PushError($"Could not clear {scope}: {e}");
            ShowResult(error: $"Nothing was cleared, something went wrong: {e.Message}");
        }
    }

    private void ShowResult(string done = "", string error = "")
    {
        _done.Text = done;
        _done.Visible = done.Length > 0;
        _error.Text = error;
        _error.Visible = error.Length > 0;
    }
}
