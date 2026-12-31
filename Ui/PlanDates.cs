using System;
using System.Globalization;

namespace mealy.Ui;

/// <summary>Weeks run Monday to Sunday (D18). Dates read in English, like the rest of the app.</summary>
public static class PlanDates
{
    private static readonly CultureInfo English = CultureInfo.InvariantCulture;

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    /// <summary>The Monday of the week <paramref name="date"/> is in.</summary>
    public static DateOnly WeekStart(DateOnly date) => date.AddDays(-(((int)date.DayOfWeek + 6) % 7));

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
