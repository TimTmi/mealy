using mealy.Repositories;
using mealy.Settings;
using mealy.Shopping;
using Microsoft.Data.Sqlite;
using Xunit;

namespace mealy.Tests;

public sealed class SettingsTests : RepositoryTestBase
{
    private static readonly DateOnly Today = new(2027, 1, 1);
    private static readonly UserSettings Defaults = new(7, false, false, DayOfWeek.Monday);

    private readonly SettingsRepository _settings;

    public SettingsTests() => _settings = new SettingsRepository(Db);

    [Fact]
    public void NewDatabase_HasTheDefaults() => Assert.Equal(Defaults, _settings.Get());

    [Fact]
    public void Save_IsReadBack()
    {
        var changed = new UserSettings(10, true, true, DayOfWeek.Sunday);

        _settings.Save(changed);

        Assert.Equal(changed, _settings.Get());
    }

    [Fact]
    public void Save_RejectsWhatTheScreenCantOffer()
    {
        Assert.Throws<SqliteException>(() => _settings.Save(Defaults with { ShoppingDays = 0 }));
        Assert.Throws<SqliteException>(() => _settings.Save(Defaults with { WeekStart = DayOfWeek.Friday }));
        Assert.Equal(Defaults, _settings.Get());
    }

    [Fact]
    public void Save_LeavesTheCurrentListsDates()
    {
        var dates = DateRange.NextDays(Today, 7);
        Shopping.Start(dates);

        _settings.Save(new UserSettings(3, true, true, DayOfWeek.Sunday));

        Assert.Equal(dates, Shopping.Get()!.Dates);
    }

    [Fact]
    public void NewListDates_NextDays_StartTomorrowOrToday()
    {
        var settings = Defaults with { ShoppingDays = 3 };

        Assert.Equal(new DateRange(new(2027, 1, 2), new(2027, 1, 4)), settings.NewListDates(Today, new(2027, 2, 1)));
        Assert.Equal(
            new DateRange(Today, new(2027, 1, 4)), (settings with { IncludesToday = true }).NewListDates(Today, null));
    }

    [Fact]
    public void NewListDates_WholePlan_RunsToTheLastPlannedDay()
    {
        var settings = Defaults with { ShopsWholePlan = true };

        Assert.Equal(new DateRange(new(2027, 1, 2), new(2027, 1, 20)), settings.NewListDates(Today, new(2027, 1, 20)));
        Assert.Equal(DateRange.Single(Today), (settings with { IncludesToday = true }).NewListDates(Today, Today));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("2026-12-20")]
    [InlineData("2027-01-01")] // only today, which is left out
    public void NewListDates_WholePlanWithNothingAhead_IsTheNext7Days(string? lastPlanned)
    {
        var settings = Defaults with { ShopsWholePlan = true, ShoppingDays = 3 };

        Assert.Equal(
            DateRange.NextDays(Today, 7),
            settings.NewListDates(Today, lastPlanned == null ? null : DateOnly.Parse(lastPlanned)));
    }
}
