using System;

namespace mealy.Shopping;

/// <summary>The planned days to shop for, both ends included. It is empty when <c>To</c> is before <c>From</c>.</summary>
public readonly record struct DateRange(DateOnly From, DateOnly To)
{
    public bool IsEmpty => To < From;

    /// <summary>The <paramref name="days"/> days after <paramref name="today"/>, and today as well if included.</summary>
    public static DateRange NextDays(DateOnly today, int days, bool includeToday = false) =>
        Until(today, today.AddDays(days), includeToday);

    /// <summary>Tomorrow, or today if included, up to <paramref name="last"/>.</summary>
    public static DateRange Until(DateOnly today, DateOnly last, bool includeToday = false) =>
        new(includeToday ? today : today.AddDays(1), last);

    public static DateRange Single(DateOnly day) => new(day, day);

    /// <summary>What is left of the week starting on <paramref name="monday"/>, today included; empty once it is over.</summary>
    public static DateRange RestOfWeek(DateOnly today, DateOnly monday) =>
        new(monday > today ? monday : today, monday.AddDays(6));

    /// <summary>The range with another first day; the last day moves along if it would come before it.</summary>
    public DateRange StartingOn(DateOnly from) => new(from, To < from ? from : To);

    /// <summary>What is left of the range from <paramref name="today"/> on, or the next 7 days once it is over.</summary>
    public DateRange UpcomingOrNextWeek(DateOnly today) =>
        To < today ? NextDays(today, 7) : StartingOn(From < today ? today : From);
}
