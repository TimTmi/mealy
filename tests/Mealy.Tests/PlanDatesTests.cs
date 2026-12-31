using mealy.Ui;
using Xunit;

namespace mealy.Tests;

public sealed class PlanDatesTests
{
    private static readonly DateOnly Today = new(2026, 12, 31);

    [Theory]
    [InlineData(0, "Today")]
    [InlineData(1, "Yesterday")]
    [InlineData(2, "2–6 days ago")]
    [InlineData(6, "2–6 days ago")]
    [InlineData(7, "Last week")]
    [InlineData(13, "Last week")]
    [InlineData(14, "2–4 weeks ago")]
    [InlineData(29, "2–4 weeks ago")]
    [InlineData(30, "Last month")]
    [InlineData(59, "Last month")]
    [InlineData(60, "2–6 months ago")]
    [InlineData(179, "2–6 months ago")]
    [InlineData(180, "Over 6 months ago")]
    public void Ago_GroupsByDaysSince(int days, string expected) =>
        Assert.Equal(expected, PlanDates.Ago(Today.AddDays(-days), Today));

    [Theory]
    [InlineData("2026-12-28", DayOfWeek.Monday, "2026-12-28")]
    [InlineData("2027-01-03", DayOfWeek.Monday, "2026-12-28")] // a Sunday ends the week
    [InlineData("2026-12-27", DayOfWeek.Sunday, "2026-12-27")]
    [InlineData("2027-01-02", DayOfWeek.Sunday, "2026-12-27")] // a Saturday ends it
    public void WeekStart_IsTheFirstDayOnOrBefore(string date, DayOfWeek first, string expected) =>
        Assert.Equal(DateOnly.Parse(expected), PlanDates.WeekStart(DateOnly.Parse(date), first));

    [Fact]
    public void Realign_BackAndForth_ReturnsToTheSameWeek()
    {
        var monday = new DateOnly(2027, 2, 1);

        var sunday = PlanDates.Realign(monday, DayOfWeek.Sunday, Today);

        Assert.Equal(new(2027, 1, 31), sunday);
        Assert.Equal(monday, PlanDates.Realign(sunday, DayOfWeek.Monday, Today));
        Assert.Equal(monday, PlanDates.Realign(monday, DayOfWeek.Monday, Today));
    }

    [Fact]
    public void Realign_KeepsTheWeekTodayIsIn()
    {
        var sunday = new DateOnly(2026, 12, 27); // today, the first day of its week

        Assert.Equal(new(2026, 12, 21), PlanDates.Realign(sunday, DayOfWeek.Monday, sunday));
    }

    [Fact]
    public void ShortDay_IsWeekdayThenDayAndMonth() => Assert.Equal("Fri 01/01", PlanDates.ShortDay(Today.AddDays(1)));

    [Fact]
    public void Ago_NoDate_IsNever() => Assert.Equal("Never", PlanDates.Ago(null, Today));
}
