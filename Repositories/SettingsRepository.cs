using System;
using System.Linq;
using mealy.Settings;

namespace mealy.Repositories;

/// <summary>The user's settings (D23): one row, there from the start with the defaults.</summary>
public sealed class SettingsRepository(Database db)
{
    public UserSettings Get() => db.Query(
        "SELECT shopping_days, shops_whole_plan, includes_today, week_start FROM settings",
        r => new UserSettings(r.GetInt32(0), r.GetBoolean(1), r.GetBoolean(2), (DayOfWeek)r.GetInt32(3))).Single();

    public void Save(UserSettings settings) => db.Execute(
        """
        UPDATE settings SET shopping_days = $days, shops_whole_plan = $wholePlan, includes_today = $today,
            week_start = $weekStart
        """,
        ("$days", settings.ShoppingDays), ("$wholePlan", settings.ShopsWholePlan),
        ("$today", settings.IncludesToday), ("$weekStart", (int)settings.WeekStart));
}
