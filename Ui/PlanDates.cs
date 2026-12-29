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

    /// <summary>"Mon 28 Dec".</summary>
    public static string Day(DateOnly date) => date.ToString("ddd d MMM", English);

    /// <summary>"Wed".</summary>
    public static string Weekday(DateOnly date) => date.ToString("ddd", English);

    /// <summary>"30/12": day then month, numbers only.</summary>
    public static string Numeric(DateOnly date) => date.ToString("dd/MM", English);

    /// <summary>"28 Dec – 3 Jan 2027", "4 – 10 Jan 2027".</summary>
    public static string Week(DateOnly start)
    {
        var end = start.AddDays(6);
        var from = start.Year != end.Year ? "d MMM yyyy" : start.Month != end.Month ? "d MMM" : "%d";
        return $"{start.ToString(from, English)} – {end.ToString("d MMM yyyy", English)}";
    }
}
