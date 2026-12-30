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

    /// <summary>"30/12/2026".</summary>
    public static string Full(DateOnly date) => date.ToString("dd/MM/yyyy", English);

    /// <summary>"28/12/2026 – 03/01/2027".</summary>
    public static string Week(DateOnly start) => $"{Full(start)} – {Full(start.AddDays(6))}";
}
