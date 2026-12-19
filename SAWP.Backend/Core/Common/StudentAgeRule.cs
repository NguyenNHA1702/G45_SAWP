using Core.Constants;

namespace Core.Common;

/// <summary>
/// The student age rule of OVR-23 (BR-79), shared by the student forms (UC-08, UC-09), the student import (UC-10),
/// class assignment (UC-18) and the class import (UC-21), so that every screen gives the same answer.
///
/// No age refuses a record. The school charter allows late entry, repeating a year and skipping one, and SAWP cannot
/// check the school's decisions behind an unusual age, so an age outside the standard is a warning that Office Staff
/// acknowledge before saving. Only a date of birth that is not a real date, or lies in the future, is an error.
/// </summary>
public static class StudentAgeRule
{
    /// <summary>The lowest grade of a primary school.</summary>
    public const int LowestGrade = 1;

    /// <summary>The highest grade of a primary school.</summary>
    public const int HighestGrade = 5;

    /// <summary>The standard age of Grade 1 under the school charter: six years, counted by year of birth.</summary>
    public const int StandardAgeOfGradeOne = 6;

    /// <summary>A date of birth before this year is not a real date of birth of a pupil.</summary>
    public const int EarliestBirthYear = 1900;

    /// <summary>A school year that starts before this year has no real start date (it was never set).</summary>
    public const int EarliestSchoolYearStart = 2000;

    /// <summary>The text of a date of birth that is not a real date.</summary>
    public const string InvalidBirthDateText = "Ngày sinh không hợp lệ.";

    /// <summary>
    /// A student's age for a school year: the year the school year starts minus the year of birth. The day and month of
    /// birth do not count (the charter counts age by year of birth).
    /// </summary>
    public static int AgeInSchoolYear(DateTime dateOfBirth, int schoolYearStartYear)
    {
        return schoolYearStartYear - dateOfBirth.Year;
    }

    /// <summary>
    /// The year a school year starts, which counts the ages. Without a school year, or for a school year whose start date
    /// was never set, the ages count from the current year.
    /// </summary>
    public static int StartYearOf(DateTime? schoolYearStartDate, DateTime today)
    {
        if (schoolYearStartDate == null || schoolYearStartDate.Value.Year < EarliestSchoolYearStart)
        {
            return today.Year;
        }
        return schoolYearStartDate.Value.Year;
    }

    /// <summary>The standard age of a grade: Grade 1 is 6, Grade 2 is 7, … Grade 5 is 10.</summary>
    public static int StandardAgeOfGrade(int grade)
    {
        return StandardAgeOfGradeOne + (grade - LowestGrade);
    }

    /// <summary>The youngest standard age of a primary-school pupil (Grade 1): 6.</summary>
    public static int YoungestStandardAge => StandardAgeOfGrade(LowestGrade);

    /// <summary>The oldest standard age of a primary-school pupil (Grade 5): 10.</summary>
    public static int OldestStandardAge => StandardAgeOfGrade(HighestGrade);

    /// <summary>
    /// The only age-related errors: a date of birth that is not a real date (empty or before 1900), or a date after
    /// today (MSG104). Returns null when the date is acceptable.
    /// </summary>
    public static string? BirthDateError(DateTime dateOfBirth, DateTime today)
    {
        if (dateOfBirth == DateTime.MinValue || dateOfBirth.Year < EarliestBirthYear)
        {
            return InvalidBirthDateText;
        }

        if (dateOfBirth.Date > today.Date)
        {
            return SystemMessages.MSG104.Content;
        }

        return null;
    }

    /// <summary>
    /// Without a grade (the student forms and the student import): an age below 6 or above 10 is a warning (MSG98).
    /// Returns null when the age is a standard primary-school age.
    /// </summary>
    public static StudentAgeWarning? WarningWithoutGrade(DateTime dateOfBirth, int schoolYearStartYear)
    {
        var age = AgeInSchoolYear(dateOfBirth, schoolYearStartYear);
        var isStandardAge = age >= YoungestStandardAge && age <= OldestStandardAge;
        if (isStandardAge)
        {
            return null;
        }

        var text = SystemMessages.MSG98.Content.Replace(SystemMessages.MSG98_PLACEHOLDER_AGE, age.ToString());
        return new StudentAgeWarning
        {
            MessageCode = SystemMessages.MSG98.Code,
            Age = age,
            Grade = null,
            GapYears = null,
            Text = text
        };
    }

    /// <summary>
    /// With a grade (class assignment and the class import, or a student who has a class): an age above the standard
    /// age of the grade is MSG99, an age below it is MSG324, each naming the gap in years. Returns null when the age is
    /// the standard age of the grade, or when the grade is not 1–5.
    /// </summary>
    public static StudentAgeWarning? WarningForGrade(DateTime dateOfBirth, int grade, int schoolYearStartYear)
    {
        var isPrimaryGrade = grade >= LowestGrade && grade <= HighestGrade;
        if (!isPrimaryGrade)
        {
            return null;
        }

        var age = AgeInSchoolYear(dateOfBirth, schoolYearStartYear);
        var standardAge = StandardAgeOfGrade(grade);
        if (age == standardAge)
        {
            return null;
        }

        SystemMessage message;
        int gapYears;
        string text;
        if (age > standardAge)
        {
            // Older than the grade: late entry, a commune decision or repeating a grade
            message = SystemMessages.MSG99;
            gapYears = age - standardAge;
            text = message.Content
                .Replace(SystemMessages.MSG99_PLACEHOLDER_GRADE, grade.ToString())
                .Replace(SystemMessages.MSG99_PLACEHOLDER_YEARS, gapYears.ToString());
        }
        else
        {
            // Younger than the grade: only skipping a grade by the principal's decision
            message = SystemMessages.MSG324;
            gapYears = standardAge - age;
            text = message.Content
                .Replace(SystemMessages.MSG324_PLACEHOLDER_GRADE, grade.ToString())
                .Replace(SystemMessages.MSG324_PLACEHOLDER_YEARS, gapYears.ToString());
        }

        return new StudentAgeWarning
        {
            MessageCode = message.Code,
            Age = age,
            Grade = grade,
            GapYears = gapYears,
            Text = text
        };
    }
}

/// <summary>
/// One age warning of <see cref="StudentAgeRule"/>. The fields are also what the audit entry records when Office Staff
/// acknowledge the warning (student code, age, grade if any, gap).
/// </summary>
public sealed class StudentAgeWarning
{
    /// <summary>MSG98 (outside 6–10, no grade), MSG99 (older than the grade) or MSG324 (younger than the grade).</summary>
    public string MessageCode { get; init; } = string.Empty;

    /// <summary>The student code, filled in by the caller when it knows the student.</summary>
    public string? StudentCode { get; set; }

    /// <summary>The age for the school year (start year minus year of birth).</summary>
    public int Age { get; init; }

    /// <summary>The grade the age was compared with; null for the no-grade rule (MSG98).</summary>
    public int? Grade { get; init; }

    /// <summary>The gap in years between the age and the standard age of the grade; null for MSG98.</summary>
    public int? GapYears { get; init; }

    /// <summary>The warning text the user sees, with its values filled in.</summary>
    public string Text { get; init; } = string.Empty;
}
