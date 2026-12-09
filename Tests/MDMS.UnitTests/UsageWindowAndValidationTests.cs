using System.ComponentModel.DataAnnotations;
using MDMS.Application.QueryParameters;
using MDMS.Application.UsageAnalyticsContracts;
using MDMS.Web.Models;
using Xunit;

namespace MDMS.UnitTests;

public sealed class UsageWindowAndValidationTests
{
    private static readonly DateOnly Anchor = new(2026, 12, 9);

    [Fact]
    public void DayChartHas24HourlySlotsIncludingEmptyHours()
    {
        var series = UsageWindow.Create("day", Anchor).Series(new Dictionary<int, decimal> { [4] = 1.25m });
        Assert.Equal(24, series.Points.Count);
        Assert.Equal("00:00", series.Points[0].Label);
        Assert.Null(series.Points[0].ConsumptionKwh);
        Assert.Equal(1.25m, series.Points[4].ConsumptionKwh);
    }

    [Fact]
    public void WeekChartHasSevenCalendarDays()
    {
        var window = UsageWindow.Create("week", Anchor);
        Assert.Equal(7, window.Series(new Dictionary<int, decimal>()).Points.Count);
        Assert.Equal(Anchor.AddDays(-6), window.From);
        Assert.Equal(Anchor, window.To);
    }

    [Fact]
    public void MonthChartHasFiveWeeklyBuckets() => Assert.Equal(5,
        UsageWindow.Create("month", Anchor).Series(new Dictionary<int, decimal>()).Points.Count);

    [Fact]
    public void YearChartHasTwelveMonthBuckets() => Assert.Equal(12,
        UsageWindow.Create("year", Anchor).Series(new Dictionary<int, decimal>()).Points.Count);

    [Fact]
    public void PeriodParsingRejectsUnknownChartPeriod() => Assert.Throws<QueryValidationException>(() =>
        UsageWindow.ParsePeriod("quarter", "week", "day", "week", "month", "year"));

    [Fact]
    public void HourlyComparisonIsLimitedToSevenDays() => Assert.Throws<QueryValidationException>(() =>
        UsageWindow.Compare("day", Anchor, new MeterUsageQuery { From = Anchor.AddDays(-7), To = Anchor }));

    [Fact]
    public void DateRangeRejectsReversedBounds() => Assert.Throws<QueryValidationException>(() =>
        UsageWindow.DateRange(Anchor, Anchor.AddDays(-1), Anchor));

    [Fact]
    public void EndUserScopeCannotChooseZone() => Assert.Throws<QueryValidationException>(() =>
        new PreviewQuery { Scope = "end-user", ZoneId = 3 }.ResolveFixed("end-user"));

    [Fact]
    public void EnterpriseScopeCannotBeNarrowedByCaller() => Assert.Throws<QueryValidationException>(() =>
        new PreviewQuery { Scope = "enterprise", ZoneId = 3 }.ResolveFixed("enterprise"));

    [Fact]
    public void ZoneSettingsFormRejectsLowThresholdAboveHighThreshold()
    {
        var model = new ZoneSettingsFormModel { HighConsumptionKwh = 10, LowConsumptionKwh = 11 };
        var results = new List<ValidationResult>();
        Assert.False(Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true));
    }
}
