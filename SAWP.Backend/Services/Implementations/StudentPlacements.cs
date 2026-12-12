using Core.Common;
using Core.Constants;
using Core.DTOs;
using Core.Entities;
using Core.Interfaces;

namespace Services.Implementations;

/// <summary>
/// The classes a student's age is checked against when the date of birth changes (OVR-23, BR-79; UC-08 and the
/// update-only student import): the student's class in the active school year and the student's class in a Draft
/// school year, if any. A student with neither is checked against the standard primary-school ages instead (MSG98).
/// </summary>
internal static class StudentPlacements
{
    /// <summary>One class of a student: its name, its grade and the start year of its school year.</summary>
    public sealed class Placement
    {
        public int StudentId { get; init; }
        public string ClassName { get; init; } = string.Empty;
        public int Grade { get; init; }
        public int SchoolYearStartYear { get; init; }
    }

    /// <summary>
    /// The current class (active school year) and the Draft-year class of each given student, by student id. A student
    /// without either class is missing from the result.
    /// </summary>
    public static async Task<Dictionary<int, List<Placement>>> LoadAsync(
        IUnitOfWork unitOfWork, IEnumerable<int> studentIds, CancellationToken cancellationToken)
    {
        var placementsByStudentId = new Dictionary<int, List<Placement>>();
        // Plain lists, so that the database query can use them in an IN (...) list
        var studentIdList = studentIds.Distinct().ToList();
        var assignmentRepository = unitOfWork.Repository<ClassAssignment>();
        var classRepository = unitOfWork.Repository<Class>();
        var schoolYearRepository = unitOfWork.Repository<SchoolYear>();
        // A test double may leave these repositories unset; then there is nothing to check against
        if (studentIdList.Count == 0 || assignmentRepository == null || classRepository == null || schoolYearRepository == null)
        {
            return placementsByStudentId;
        }

        // IsActive: the class of the active school year; IsDraft: the class of a Draft school year (UC-16 A1, BR-72)
        var assignments = await assignmentRepository.FindAsync(
            assignment => (assignment.IsActive || assignment.IsDraft) && studentIdList.Contains(assignment.StudentId),
            cancellationToken);
        if (assignments == null || assignments.Count == 0)
        {
            return placementsByStudentId;
        }

        var classIds = new List<int>();
        foreach (var assignment in assignments)
        {
            if (!classIds.Contains(assignment.ClassId))
            {
                classIds.Add(assignment.ClassId);
            }
        }
        var classes = await classRepository.FindAsync(cls => classIds.Contains(cls.Id), cancellationToken);

        var schoolYearIds = new List<int>();
        foreach (var cls in classes)
        {
            if (!schoolYearIds.Contains(cls.SchoolYearId))
            {
                schoolYearIds.Add(cls.SchoolYearId);
            }
        }
        var schoolYears = await schoolYearRepository.FindAsync(year => schoolYearIds.Contains(year.Id), cancellationToken);

        foreach (var assignment in assignments)
        {
            var cls = classes.FirstOrDefault(candidate => candidate.Id == assignment.ClassId);
            if (cls == null)
            {
                continue;
            }

            var schoolYear = schoolYears.FirstOrDefault(candidate => candidate.Id == cls.SchoolYearId);
            if (schoolYear == null)
            {
                continue;
            }

            // An archived school year is history: its class is not the student's class any more
            var isActiveYear = string.Equals(schoolYear.Status, SchoolYearStatuses.Active, StringComparison.OrdinalIgnoreCase);
            var isDraftYear = string.Equals(schoolYear.Status, SchoolYearStatuses.Draft, StringComparison.OrdinalIgnoreCase);
            if (!isActiveYear && !isDraftYear)
            {
                continue;
            }

            if (!placementsByStudentId.TryGetValue(assignment.StudentId, out var placements))
            {
                placements = new List<Placement>();
                placementsByStudentId[assignment.StudentId] = placements;
            }

            placements.Add(new Placement
            {
                StudentId = assignment.StudentId,
                ClassName = cls.ClassName,
                Grade = cls.Grade,
                SchoolYearStartYear = StudentAgeRule.StartYearOf(schoolYear.StartDate, DateTime.UtcNow)
            });
        }

        return placementsByStudentId;
    }

    /// <summary>
    /// The classes already loaded with a student (its current class, as the student profile query loads it), for when
    /// <see cref="LoadAsync"/> finds none. Assignments whose class or school year is not loaded are left out.
    /// </summary>
    public static List<Placement> FromLoadedAssignments(Student student, DateTime today)
    {
        var placements = new List<Placement>();
        if (student.ClassAssignments == null)
        {
            return placements;
        }

        foreach (var assignment in student.ClassAssignments)
        {
            var isCurrentOrDraft = assignment.IsActive || assignment.IsDraft;
            if (!isCurrentOrDraft || assignment.Class == null || assignment.Class.SchoolYear == null)
            {
                continue;
            }

            placements.Add(new Placement
            {
                StudentId = student.Id,
                ClassName = assignment.Class.ClassName,
                Grade = assignment.Class.Grade,
                SchoolYearStartYear = StudentAgeRule.StartYearOf(assignment.Class.SchoolYear.StartDate, today)
            });
        }
        return placements;
    }

    /// <summary>
    /// The answer when an age warning has not been acknowledged yet (OVR-23, BR-79): nothing is saved, the code is the
    /// first warning's message (MSG98, MSG99 or MSG324) and the errors list every warning text, so that the screen can
    /// show them and ask Office Staff to acknowledge them.
    /// </summary>
    public static ApiResponse<T> AgeWarningAnswer<T>(List<StudentAgeWarning> warnings)
    {
        var message = SystemMessages.GetByCode(warnings[0].MessageCode) ?? SystemMessages.MSG98;
        var texts = new List<string>();
        foreach (var warning in warnings)
        {
            texts.Add(warning.Text);
        }
        return ApiResponse<T>.Fail(message, texts);
    }

    /// <summary>
    /// The age warnings of a (new or changed) date of birth: against the grade of each class the student has, or, when
    /// the student has no class, against the standard primary-school ages of the given school year (MSG98).
    /// </summary>
    public static List<StudentAgeWarning> WarningsFor(
        DateTime dateOfBirth, List<Placement>? placements, int schoolYearStartYearWithoutClass, string? studentCode)
    {
        var warnings = new List<StudentAgeWarning>();
        if (placements == null || placements.Count == 0)
        {
            var warning = StudentAgeRule.WarningWithoutGrade(dateOfBirth, schoolYearStartYearWithoutClass);
            if (warning != null)
            {
                warning.StudentCode = studentCode;
                warnings.Add(warning);
            }
            return warnings;
        }

        foreach (var placement in placements)
        {
            var warning = StudentAgeRule.WarningForGrade(dateOfBirth, placement.Grade, placement.SchoolYearStartYear);
            if (warning == null)
            {
                continue;
            }

            // The same text twice (e.g. Grade 2 this year and Grade 3 in the Draft year) is shown once
            var alreadyListed = warnings.Any(listed => listed.Text == warning.Text);
            if (alreadyListed)
            {
                continue;
            }

            warning.StudentCode = studentCode;
            warnings.Add(warning);
        }
        return warnings;
    }
}
