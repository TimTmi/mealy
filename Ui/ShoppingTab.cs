using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using mealy.Pdf;
using mealy.Shopping;

namespace mealy.Ui;

/// <summary>
/// The Shopping screen (D20, D21): the user's one shopping list, by ingredient category, to tick off, change and add
/// to. The chips set the list's dates: from tomorrow on (or today, if included), or between two picked days, which
/// always read as the list's own. Without a list it starts one for the next 7 days. The week view can start one for
/// its week, which then gets a chip of its own. Reloads whenever it becomes visible.
/// </summary>
public partial class ShoppingTab : VBoxContainer
{
    // The ids of the Share menu's items in the scene.
    private const int CopyItem = 0;
    private const int PdfItem = 1;

    private enum Mode { Today, NextWeek, NextDays, Custom, OnDay, WholePlan, PlanWeek }

    private static readonly PackedScene RowScene = GD.Load<PackedScene>("res://Ui/ShoppingRow.tscn");

    private readonly Dictionary<Mode, Button> _chips = [];
    private Control _daysBox = null!;
    private LineEdit _days = null!;
    private Control _customBox = null!;
    private Button _from = null!;
    private Button _to = null!;
    private CheckBox _includeToday = null!;
    private DayCalendar _calendar = null!;
    private Label _range = null!;
    private Button _reset = null!;
    private MenuButton _share = null!;
    private FileDialog _pdfDialog = null!;
    private Label _pdfError = null!;
    private Control _confirm = null!;
    private Label _question = null!;
    private Button _replace = null!;
    private Button _keep = null!;
    private Label _over = null!;
    private ShoppingAdd _add = null!;
    private Label _empty = null!;
    private ScrollContainer _scroll = null!;
    private Container _rows = null!;

    // The chip that set the dates; Custom once it would give others, e.g. "Next 7 days" a day later.
    private Mode _mode = Mode.NextWeek;
    private int _dayCount = 14;
    private DateOnly _day;
    private DateOnly _monday;
    private ShoppingList _list = null!;
    private (Mode Mode, DateRange Dates) _asked;
    private byte[] _pdf = []; // waiting for a place to be saved

    private App App => (App)GetTree().CurrentScene;

    public override void _Ready()
    {
        _daysBox = GetNode<Control>("%NextDays");
        _days = GetNode<LineEdit>("%Days");
        _customBox = GetNode<Control>("%Custom");
        _from = GetNode<Button>("%From");
        _to = GetNode<Button>("%To");
        _includeToday = GetNode<CheckBox>("%IncludeToday");
        _calendar = GetNode<DayCalendar>("%Calendar");
        _range = GetNode<Label>("%Range");
        _reset = GetNode<Button>("%Reset");
        _share = GetNode<MenuButton>("%Share");
        _pdfDialog = GetNode<FileDialog>("%PdfDialog");
        _pdfError = GetNode<Label>("%PdfError");
        _confirm = GetNode<Control>("%Confirm");
        _question = GetNode<Label>("%Question");
        _replace = GetNode<Button>("%Replace");
        _keep = GetNode<Button>("%Keep");
        _over = GetNode<Label>("%Over");
        _add = GetNode<ShoppingAdd>("%Add");
        _empty = GetNode<Label>("%Empty");
        _scroll = GetNode<ScrollContainer>("%Scroll");
        _rows = GetNode<Container>("%Rows");

        foreach (var mode in Enum.GetValues<Mode>().Where(m => m is not (Mode.NextDays or Mode.Custom)))
            _chips[mode] = GetNode<Button>($"%{mode}");
        foreach (var (mode, chip) in _chips.Where(c => c.Key != Mode.OnDay))
            chip.Pressed += () => SetDates(mode);

        // These change nothing until a day is picked.
        _chips[Mode.OnDay].Pressed += () =>
        {
            ShowDates(); // the press toggled the chip
            var today = PlanDates.Today;
            _calendar.Open(_chips[Mode.OnDay], _day < today ? today.AddDays(1) : _day, today, day =>
            {
                _day = day;
                SetDates(Mode.OnDay);
            });
        };
        _from.Pressed += () => _calendar.Open(
            _from, Latest(_list.Dates.From, PlanDates.Today), PlanDates.Today,
            day => SetDates(Mode.Custom, _list.Dates.StartingOn(day)));
        _to.Pressed += () =>
        {
            var first = Latest(_list.Dates.From, PlanDates.Today);
            _calendar.Open(_to, Latest(_list.Dates.To, first), first,
                day => SetDates(Mode.Custom, _list.Dates with { To = day }));
        };
        _includeToday.Toggled += _ => SetDates(_mode);

        // Tabbing through the field doesn't pick it; a click, typing or Enter does.
        _daysBox.GuiInput += e =>
        {
            if (!IsClick(e))
                return;
            _days.GrabFocus();
            SetDates(Mode.NextDays);
        };
        _days.GuiInput += e =>
        {
            if (IsClick(e))
                SetDates(Mode.NextDays);
        };
        _days.TextChanged += TypeDays;
        _days.TextSubmitted += _ =>
        {
            ShowDays();
            SetDates(Mode.NextDays);
        };
        _days.FocusExited += ShowDays;

        // Only enabled while there is something to lose, so it always asks.
        _reset.Pressed += () => Ask(_mode, _list.Dates, "Reset this list?", "Reset");
        _replace.Pressed += () =>
        {
            _add.GrabFocus(); // this button is about to hide, and a clean list can't be reset
            StartNew(_asked.Mode, _asked.Dates);
        };
        _keep.Pressed += () =>
        {
            _reset.GrabFocus();
            _confirm.Hide();
        };
        _share.AboutToPopup += ShowShareItems;
        _share.GetPopup().IdPressed += id =>
        {
            _pdfError.Hide();
            if (id == PdfItem)
                AskWhereToSave();
            else
                Copy();
        };
        _pdfDialog.FileSelected += SavePdf;

        _add.OnList = id =>
            _list.Items.FirstOrDefault(i => i.Ingredient.Id == id && !i.IsRemoved)?.Needed ?? 0;
        _add.IngredientAdded += (ingredient, amount) =>
        {
            App.Shopping.AddAmount(ingredient.Id, amount);
            ShowList();
            Reveal(ingredient.Name);
        };
        _add.ExtraAdded += name =>
        {
            App.Shopping.AddExtra(name);
            ShowList();
            Reveal(name);
        };

        // Also fires when an ancestor is shown or hidden.
        VisibilityChanged += () =>
        {
            if (IsVisibleInTree())
                Reload();
        };
        if (IsVisibleInTree())
            Reload();
    }

    /// <summary>
    /// Starts a new list for what is left of the week starting on <paramref name="monday"/>, asking first if the
    /// current one would lose anything.
    /// </summary>
    public void StartWeek(DateOnly monday)
    {
        _monday = monday;
        Reload();

        var dates = DatesOf(Mode.PlanWeek);
        if (dates.IsEmpty)
            return;
        if (_list.HasChanges)
            Ask(Mode.PlanWeek, dates, $"Start a new list for {PlanDates.Range(dates.From, dates.To)}?", "Start new");
        else
            StartNew(Mode.PlanWeek, dates);
    }

    private static bool IsClick(InputEvent e) =>
        e is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true };

    private static DateOnly Latest(DateOnly a, DateOnly b) => a > b ? a : b;

    // Applies the count as it is typed; while it is empty or 0 the last one stands, and leaving the field shows it.
    private void TypeDays(string text)
    {
        var digits = string.Concat(text.Where(char.IsAsciiDigit));
        if (digits != text)
        {
            var caret = _days.CaretColumn;
            _days.Text = digits;
            _days.CaretColumn = Math.Min(caret, digits.Length);
        }

        if (int.TryParse(digits, out var days) && days > 0)
        {
            _dayCount = days;
            SetDates(Mode.NextDays);
        }
    }

    private void ShowDays() => _days.Text = $"{_dayCount}";

    /// <summary>The dates a chip stands for today. Empty when there are none, e.g. nothing is planned.</summary>
    private DateRange DatesOf(Mode mode)
    {
        var today = PlanDates.Today;
        var includeToday = _includeToday.ButtonPressed;
        return mode switch
        {
            Mode.Today => DateRange.Single(today),
            Mode.NextWeek => DateRange.NextDays(today, 7, includeToday),
            Mode.NextDays => DateRange.NextDays(today, _dayCount, includeToday),
            Mode.OnDay => DateRange.Single(_day),
            Mode.WholePlan => DateRange.Until(today, App.Plans.LastDate() ?? today.AddDays(-1), includeToday),
            Mode.PlanWeek => DateRange.RestOfWeek(today, _monday), // empty until the week view opened one
            _ => _list.Dates,
        };
    }

    private void SetDates(Mode mode) => SetDates(mode, DatesOf(mode));

    // Keeps ticks, edits and extras.
    private void SetDates(Mode mode, DateRange dates)
    {
        if (!dates.IsEmpty)
        {
            _mode = mode;
            App.Shopping.SetDates(dates);
        }

        Reload();
    }

    // Before a clean list for these dates replaces the current one.
    private void Ask(Mode mode, DateRange dates, string question, string answer)
    {
        _asked = (mode, dates);
        _question.Text = $"{question} Ticks, changed amounts and added items will be cleared.";
        _replace.Text = answer;
        _confirm.Show();
        _keep.GrabFocus();
    }

    private void StartNew(Mode mode, DateRange dates)
    {
        _mode = mode;
        App.Shopping.Start(dates);
        Reload();
    }

    private void Reload()
    {
        if (App.Shopping.Get() == null)
            App.Shopping.Start(DateRange.NextDays(PlanDates.Today, 7));
        _confirm.Hide();
        _pdfError.Hide();
        ShowList();
        ShowDates();
        _add.Ingredients = App.Ingredients.GetAll();
    }

    private void ShowDates()
    {
        var dates = _list.Dates;
        if (DatesOf(_mode) != dates)
            _mode = Mode.Custom;

        foreach (var (mode, chip) in _chips)
            chip.SetPressedNoSignal(mode == _mode);
        ShowPressed(_daysBox, _mode == Mode.NextDays);
        ShowPressed(_customBox, _mode == Mode.Custom);
        _from.Text = PlanDates.ShortDay(dates.From);
        _to.Text = PlanDates.ShortDay(dates.To);
        _chips[Mode.WholePlan].Disabled = DatesOf(Mode.WholePlan).IsEmpty;
        _chips[Mode.WholePlan].TooltipText = _chips[Mode.WholePlan].Disabled ? "Nothing is planned for the coming days" : "";
        var week = DatesOf(Mode.PlanWeek);
        _chips[Mode.PlanWeek].Visible = !week.IsEmpty;
        _chips[Mode.PlanWeek].Text = $"Week {PlanDates.Numeric(_monday)} – {PlanDates.Numeric(week.To)}";
        // The others say themselves whether today is in them.
        _includeToday.Visible = _mode is Mode.NextWeek or Mode.NextDays or Mode.WholePlan;
        _range.Text = PlanDates.Range(dates.From, dates.To);
        _over.Visible = dates.To < PlanDates.Today;
    }

    /// <summary>Makes a chip that is a panel look pressed or not.</summary>
    private static void ShowPressed(Control box, bool pressed)
    {
        box.ThemeTypeVariation = pressed ? "ChipBoxPressed" : "ChipBox";
        foreach (var label in box.GetNode("Layout").GetChildren().OfType<Label>())
            label.ThemeTypeVariation = pressed ? "OnAccentLabel" : "MutedLabel";
    }

    private void LoadList()
    {
        _list = App.Shopping.Get()!;
        _reset.Disabled = !_list.HasChanges;
    }

    private void ShowList()
    {
        LoadList();
        _empty.Visible = _list.Items.Count == 0 && _list.Extras.Count == 0;
        foreach (var child in _rows.GetChildren())
        {
            _rows.RemoveChild(child);
            child.QueueFree();
        }

        foreach (var category in _list.Items.GroupBy(i => i.Ingredient.Category.Id))
        {
            AddHeading(category.First().Ingredient.Category.Name);
            foreach (var item in category)
                AddItem(item);
        }

        if (_list.Extras.Count > 0)
            AddHeading(ShoppingText.Extras);
        foreach (var extra in _list.Extras)
            AddExtra(extra);
    }

    private void AddHeading(string text)
    {
        if (_rows.GetChildCount() > 0)
            _rows.AddChild(new HSeparator());
        _rows.AddChild(new TileHeading(text));
    }

    private void AddItem(ShoppingItem item)
    {
        var id = item.Ingredient.Id;
        var row = AddRow();
        row.ShowItem(item);
        row.BoughtToggled += bought => Change(() => App.Shopping.SetBought(id, bought));
        row.AmountEntered += amount => Change(() => App.Shopping.SetAmount(id, amount));
        row.RemovedToggled += removed => Change(() => App.Shopping.SetRemoved(id, removed));

        void Change(Action change)
        {
            change();
            LoadList();
            row.ShowItem(_list.Items.Single(i => i.Ingredient.Id == id));
        }
    }

    private void AddExtra(ShoppingExtra extra)
    {
        var row = AddRow();
        row.ShowExtra(extra);
        row.BoughtToggled += bought => Change(() => App.Shopping.SetExtraBought(extra.Id, bought));
        row.RemovedToggled += removed => Change(() => App.Shopping.SetExtraRemoved(extra.Id, removed));

        void Change(Action change)
        {
            change();
            LoadList();
            row.ShowExtra(_list.Extras.Single(e => e.Id == extra.Id));
        }
    }

    // A row reports a change and is updated in place, so it keeps its focus and the list its scroll.
    private ShoppingRow AddRow()
    {
        var row = RowScene.Instantiate<ShoppingRow>();
        _rows.AddChild(row);
        return row;
    }

    // Scrolls to what was just added, once the rebuilt rows have their places.
    private async void Reveal(string name)
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (_rows.GetChildren().OfType<ShoppingRow>().LastOrDefault(
                r => r.ItemName.Equals(name, StringComparison.OrdinalIgnoreCase)) is { } row)
            _scroll.EnsureControlVisible(row);
    }

    // Each can have nothing to share: a PDF also shows the plan, so it makes sense with everything bought.
    private void ShowShareItems()
    {
        SetItem(CopyItem, ShoppingText.Format(_list).Length > 0, "Nothing left to buy");
        SetItem(PdfItem, App.Shopping.GetWeeks().Any(w => !w.IsEmpty), "Nothing planned or left to buy");

        void SetItem(int id, bool isEnabled, string whyNot)
        {
            var popup = _share.GetPopup();
            var index = popup.GetItemIndex(id);
            popup.SetItemDisabled(index, !isEnabled);
            popup.SetItemTooltip(index, isEnabled ? "" : whyNot);
        }
    }

    private void Copy()
    {
        DisplayServer.ClipboardSet(ShoppingText.Format(_list));
        ShowShared("Copied");
    }

    // The PDF is made first: the system's dialog doesn't block the app, and the file should match its name.
    private void AskWhereToSave()
    {
        _pdf = ShoppingPdf.Create(App.Shopping.GetWeeks(), App.MealTypes.GetAll());
        if (_pdfDialog.CurrentFile.Length == 0) // the first time; after that the last folder used stands
            _pdfDialog.CurrentDir = OS.GetSystemDir(OS.SystemDir.Documents);
        _pdfDialog.CurrentFile = ShoppingPdf.FileName(_list.Dates);
        _pdfDialog.PopupFileDialog();
    }

    // Through Godot's FileAccess, since on Android the dialog gives a URI instead of a path.
    private void SavePdf(string path)
    {
        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        var error = file == null ? FileAccess.GetOpenError() : Error.Ok;
        if (file != null)
        {
            var isStored = file.StoreBuffer(_pdf);
            file.Flush();
            error = file.GetError();
            if (error == Error.Ok && !isStored)
                error = Error.FileCantWrite;
        }

        _pdfError.Visible = error != Error.Ok;
        _pdfError.Text = $"The PDF could not be saved to {path} ({error}). Try another folder.";
        if (error == Error.Ok)
            ShowShared("Saved");
    }

    // Says so on the button for a moment.
    private async void ShowShared(string done)
    {
        _share.Text = done;
        await ToSignal(GetTree().CreateTimer(2), SceneTreeTimer.SignalName.Timeout);
        _share.Text = "Share";
    }
}
