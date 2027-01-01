using PrerollPlus.Core;

namespace PrerollPlus.Tests;

public sealed class DateRuleTests
{
    private static DateRule Yearly(int fromMonth, int fromDay, int toMonth, int toDay) => DateRule.Yearly(new(fromMonth, fromDay), new(toMonth, toDay));

    [Theory]
    [InlineData("2026-12-29", false)]
    [InlineData("2026-12-30", true)]
    [InlineData("2026-12-31", true)]
    [InlineData("2027-01-01", true)]
    [InlineData("2027-01-03", true)]
    [InlineData("2027-01-07", true)]
    [InlineData("2027-01-08", false)]
    [InlineData("2027-06-01", false)]
    public void Across_New_Year(string day, bool applies) =>
        Assert.Equal(applies, Yearly(12, 30, 1, 7).Includes(DateOnly.Parse(day)));

    [Theory]
    [InlineData("2026-11-30", false)]
    [InlineData("2026-12-01", true)]
    [InlineData("2026-12-26", true)]
    [InlineData("2026-12-27", false)]
    public void First_and_last_day_are_included(string day, bool applies) =>
        Assert.Equal(applies, Yearly(12, 1, 12, 26).Includes(DateOnly.Parse(day)));

    [Theory]
    [InlineData("2027-02-28", true)]
    [InlineData("2027-03-01", false)]
    [InlineData("2028-02-29", true)]
    [InlineData("2028-03-01", false)]
    public void Ending_on_29_February(string day, bool applies) =>
        Assert.Equal(applies, Yearly(2, 10, 2, 29).Includes(DateOnly.Parse(day)));

    [Theory]
    [InlineData("2024-03-31")]
    [InlineData("2025-04-20")]
    [InlineData("2026-04-05")]
    [InlineData("2027-03-28")]
    [InlineData("2028-04-16")]
    [InlineData("2029-04-01")]
    [InlineData("2030-04-21")]
    [InlineData("2031-04-13")]
    [InlineData("2032-03-28")]
    [InlineData("2033-04-17")]
    [InlineData("2034-04-09")]
    [InlineData("2035-03-25")]
    public void Easter_Sunday(string day)
    {
        var sunday = DateOnly.Parse(day);
        Assert.Equal(sunday, DateRule.EasterSunday(sunday.Year));
    }

    [Theory]
    [InlineData("2027-03-13", false)]
    [InlineData("2027-03-14", true)]
    [InlineData("2027-03-29", true)]
    [InlineData("2027-03-30", false)]
    public void Around_Easter_2027(string day, bool applies) =>
        Assert.Equal(applies, DateRule.AroundEaster(-14, 1).Includes(DateOnly.Parse(day)));
}
