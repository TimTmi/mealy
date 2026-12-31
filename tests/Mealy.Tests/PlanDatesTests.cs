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

    [Fact]
    public void ShortDay_IsWeekdayThenDayAndMonth() => Assert.Equal("Fri 01/01", PlanDates.ShortDay(Today.AddDays(1)));

    [Fact]
    public void Ago_NoDate_IsNever() => Assert.Equal("Never", PlanDates.Ago(null, Today));
}
