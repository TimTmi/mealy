using System;
using System.Globalization;

namespace mealy.Ui;

/// <summary>Weeks start on the day the user set (D23). Dates read in English, like the rest of the app.</summary>
public static class PlanDates
{
    private static readonly CultureInfo English = CultureInfo.InvariantCulture;

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    /// <summary>The first day of the week <paramref name="date"/> is in, for weeks starting on <paramref name="first"/>.</summary>
    public static DateOnly WeekStart(DateOnly date, DayOfWeek first) =>
        date.AddDays(-((date.DayOfWeek - first + 7) % 7));

    /// <summary>
    /// The start of the week closest to the one at <paramref name="start"/>, now that weeks start on
    /// <paramref name="first"/>. The week today is in stays that one.
    /// </summary>
    public static DateOnly Realign(DateOnly start, DayOfWeek first, DateOnly today)
    {
        var isCurrent = start <= today && today < start.AddDays(7);
        return WeekStart(isCurrent ? today : start.AddDays(3), first); // the middle day, so it can't drift
    }

    /// <summary>"Wed 30/12/2026".</summary>
    public static string Day(DateOnly date) => date.ToString("ddd dd/MM/yyyy", English);

    /// <summary>"Wed".</summary>
    public static string Weekday(DateOnly date) => date.ToString("ddd", English);

    /// <summary>"30/12": day then month, numbers only.</summary>
    public static string Numeric(DateOnly date) => date.ToString("dd/MM", English);

    /// <summary>"Wed 30/12".</summary>
    public static string ShortDay(DateOnly date) => $"{Weekday(date)} {Numeric(date)}";

    /// <summary>"30/12/2026".</summary>
    public static string Full(DateOnly date) => date.ToString("dd/MM/yyyy", English);

    /// <summary>"January 2027".</summary>
    public static string Month(DateOnly date) => date.ToString("MMMM yyyy", English);

    /// <summary>"28/12/2026 – 03/01/2027".</summary>
    public static string Week(DateOnly start) => Range(start, start.AddDays(6));

    /// <summary>"01/01/2027 – 07/01/2027"; a single day once.</summary>
    public static string Range(DateOnly from, DateOnly to) => from == to ? Full(from) : $"{Full(from)} – {Full(to)}";

    /// <summary>
    /// How long ago <paramref name="date"/> was, in broad steps: "Today", "Yesterday", "2–6 days ago", "Last week",
    /// "2–4 weeks ago", "Last month", "2–6 months ago", "Over 6 months ago"; no date: "Never".
    /// </summary>
    public static string Ago(DateOnly? date, DateOnly today) => (today.DayNumber - date?.DayNumber) switch
    {
        null => "Never",
        <= 0 => "Today",
        1 => "Yesterday",
        < 7 => "2–6 days ago",
        < 14 => "Last week",
        < 30 => "2–4 weeks ago",
        < 60 => "Last month",
        < 180 => "2–6 months ago",
        _ => "Over 6 months ago",
    };
}
