using System;
using mealy.Shopping;

namespace mealy.Settings;

/// <summary>What the user set on the Settings screen (D23).</summary>
/// <param name="ShoppingDays">How many days a new shopping list covers, unless it covers the whole plan.</param>
/// <param name="ShopsWholePlan">Whether a new shopping list covers all planned days ahead.</param>
/// <param name="IncludesToday">Whether shopping ranges start today rather than tomorrow.</param>
/// <param name="WeekStart">The first day of the week: Monday or Sunday.</param>
public sealed record UserSettings(int ShoppingDays, bool ShopsWholePlan, bool IncludesToday, DayOfWeek WeekStart)
{
    public const int DaysInWeek = 7;

    /// <summary>
    /// The days of a list that starts by itself. With nothing planned ahead the whole plan is no range, so it is the
    /// next 7 days then.
    /// </summary>
    /// <param name="lastPlanned">The last day with a plan, if any.</param>
    public DateRange NewListDates(DateOnly today, DateOnly? lastPlanned)
    {
        if (!ShopsWholePlan)
            return DateRange.NextDays(today, ShoppingDays, IncludesToday);
        var plan = DateRange.Until(today, lastPlanned ?? today.AddDays(-1), IncludesToday);
        return plan.IsEmpty ? DateRange.NextDays(today, DaysInWeek, IncludesToday) : plan;
    }
}
