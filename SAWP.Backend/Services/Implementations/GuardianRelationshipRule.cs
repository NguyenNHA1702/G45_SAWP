using Core.Constants;
using Core.Entities;
using Core.Enums;

namespace Services.Implementations;

/// <summary>
/// OVR-75: one guardian record is one person, so it cannot be the Father (Bố) of one student and the Mother (Mẹ) of
/// another. "Người giám hộ" and "Người thân khác" go with either: a mother can be the legal guardian of a niece.
/// Used by the student forms, the new-students import and the update import.
/// </summary>
public static class GuardianRelationshipRule
{
    /// <summary>True when one relationship is Father and the other is Mother.</summary>
    public static bool Contradicts(RelationshipTypes first, RelationshipTypes second)
    {
        var fatherAndMother = first == RelationshipTypes.Father && second == RelationshipTypes.Mother;
        var motherAndFather = first == RelationshipTypes.Mother && second == RelationshipTypes.Father;
        return fatherAndMother || motherAndFather;
    }

    /// <summary>
    /// MSG349 when <paramref name="record"/> is already linked as the opposite parent to another student; null otherwise.
    /// The record's links must be loaded with their students. The link of <paramref name="studentIdToSkip"/> (the student
    /// being changed) is not compared.
    /// </summary>
    public static string? ClashWithStoredLinks(Guardian record, RelationshipTypes relationship, int? studentIdToSkip)
    {
        foreach (var link in record.StudentGuardians)
        {
            if (studentIdToSkip != null && link.StudentId == studentIdToSkip.Value)
            {
                continue;
            }
            if (!Contradicts(link.Relationship, relationship))
            {
                continue;
            }
            return Message(record.FullName, link.Relationship, StudentLabel(link.Student), relationship);
        }
        return null;
    }

    /// <summary>The MSG349 text, with each part as it should appear (a caller may mark parts as keys first).</summary>
    public static string Message(string guardianName, RelationshipTypes otherRelationship, string otherStudent, RelationshipTypes relationship)
    {
        return SystemMessages.MSG349.Content
            .Replace(SystemMessages.MSG349_PLACEHOLDER_GUARDIAN_NAME, guardianName)
            .Replace(SystemMessages.MSG349_PLACEHOLDER_OTHER_RELATIONSHIP, ShortName(otherRelationship))
            .Replace(SystemMessages.MSG349_PLACEHOLDER_OTHER_STUDENT, otherStudent)
            .Replace(SystemMessages.MSG349_PLACEHOLDER_RELATIONSHIP, ShortName(relationship));
    }

    /// <summary>"Bố" or "Mẹ", the words of the relationship column; other relationships never reach the message.</summary>
    public static string ShortName(RelationshipTypes relationship)
    {
        if (relationship == RelationshipTypes.Father)
        {
            return "Bố";
        }
        if (relationship == RelationshipTypes.Mother)
        {
            return "Mẹ";
        }
        return relationship.ToVietnamese();
    }

    /// <summary>"Nguyễn Văn An (HS2026001)"; only the code when the name is missing.</summary>
    public static string StudentLabel(Student? student)
    {
        if (student == null)
        {
            return "khác";
        }
        if (string.IsNullOrWhiteSpace(student.FullName))
        {
            return student.StudentCode;
        }
        return $"{student.FullName} ({student.StudentCode})";
    }
}
