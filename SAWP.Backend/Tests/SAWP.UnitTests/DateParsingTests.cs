using Core.Common;
using FluentAssertions;

namespace SAWP.UnitTests;

/// <summary>
/// Dates typed as text (the student import's date of birth, other date fields): only real calendar days are accepted.
/// The check itself is done by .NET (DateTime.TryParseExact builds a real date or fails); these tests make sure it stays
/// that way, including the leap-year rule (every 4 years, except years divisible by 100 that are not divisible by 400).
/// </summary>
public class DateParsingTests
{
    [Theory]
    [InlineData("29/02/2024", 2024, 2, 29)] // leap year (divisible by 4)
    [InlineData("29/02/2000", 2000, 2, 29)] // leap year (divisible by 400)
    [InlineData("28/02/2023", 2023, 2, 28)] // last day of February in a common year
    [InlineData("30/04/2020", 2020, 4, 30)] // last day of a 30-day month
    [InlineData("31/12/2020", 2020, 12, 31)] // last day of a 31-day month
    [InlineData("01/01/2020", 2020, 1, 1)]
    [InlineData("1/1/2020", 2020, 1, 1)] // day and month may have one digit
    [InlineData("5/03/2020", 2020, 3, 5)]
    [InlineData(" 15/03/2020 ", 2020, 3, 15)] // leading and trailing spaces are ignored
    public void ExcelSlashDate_RealCalendarDay_IsAccepted(string typed, int year, int month, int day)
    {
        var accepted = StudentValidationHelper.TryParseExcelDateSlashOnly(typed, out var parsed);

        accepted.Should().BeTrue();
        parsed.Should().Be(new DateTime(year, month, day));
    }

    [Theory]
    [InlineData("29/02/2023")] // 2023 is not a leap year
    [InlineData("29/02/1900")] // divisible by 100 but not by 400: not a leap year
    [InlineData("30/02/2024")] // February never has 30 days
    [InlineData("31/04/2020")] // April has 30 days
    [InlineData("31/06/2020")] // June has 30 days
    [InlineData("31/09/2020")] // September has 30 days
    [InlineData("31/11/2020")] // November has 30 days
    [InlineData("32/01/2020")] // day out of range
    [InlineData("00/01/2020")] // day out of range
    [InlineData("15/13/2020")] // month out of range
    [InlineData("15/00/2020")] // month out of range
    [InlineData("03/15/2020")] // month first (US order) is not accepted
    [InlineData("15/03/20")] // two-digit year
    [InlineData("15/03/02020")] // five-digit year
    [InlineData("15-03-2020")] // the import accepts slashes only
    [InlineData("2020-03-15")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void ExcelSlashDate_NotARealCalendarDay_IsRefused(string? typed)
    {
        var accepted = StudentValidationHelper.TryParseExcelDateSlashOnly(typed, out _);

        accepted.Should().BeFalse();
    }

    [Theory]
    [InlineData("29/02/2024", 2024, 2, 29)]
    [InlineData("29-02-2024", 2024, 2, 29)]
    [InlineData("2024-02-29", 2024, 2, 29)]
    [InlineData("2024/02/29", 2024, 2, 29)]
    public void StrictDate_LeapDayInEveryAcceptedFormat_IsAccepted(string typed, int year, int month, int day)
    {
        var accepted = StudentValidationHelper.TryParseStrictDate(typed, out var parsed);

        accepted.Should().BeTrue();
        parsed.Should().Be(new DateTime(year, month, day));
    }

    [Theory]
    [InlineData("29/02/2023")] // not a leap year
    [InlineData("29-02-1900")] // not a leap year
    [InlineData("2023-02-29")] // not a leap year
    [InlineData("2020/04/31")] // April has 30 days
    [InlineData("32-01-2020")] // day out of range
    [InlineData("2020-13-01")] // month out of range
    public void StrictDate_NotARealCalendarDay_IsRefused(string typed)
    {
        var accepted = StudentValidationHelper.TryParseStrictDate(typed, out _);

        accepted.Should().BeFalse();
    }
}
