using Core.Entities;
using Core.Enums;
using FluentAssertions;
using Services.Implementations;
using Xunit;

namespace SAWP.UnitTests;

/// <summary>OVR-75: one guardian record cannot be the Father (Bố) of one student and the Mother (Mẹ) of another.</summary>
public class GuardianRelationshipRuleTests
{
    [Theory]
    [InlineData(RelationshipTypes.Father, RelationshipTypes.Mother, true)]
    [InlineData(RelationshipTypes.Mother, RelationshipTypes.Father, true)]
    [InlineData(RelationshipTypes.Father, RelationshipTypes.Father, false)]
    [InlineData(RelationshipTypes.Mother, RelationshipTypes.Mother, false)]
    [InlineData(RelationshipTypes.Mother, RelationshipTypes.Guardian, false)]
    [InlineData(RelationshipTypes.Father, RelationshipTypes.Guardian, false)]
    [InlineData(RelationshipTypes.Guardian, RelationshipTypes.Other, false)]
    public void OVR75_OnlyFatherWithMotherContradicts(RelationshipTypes first, RelationshipTypes second, bool contradicts)
    {
        GuardianRelationshipRule.Contradicts(first, second).Should().Be(contradicts);
    }

    private static Guardian FatherOf(params (int Id, string Code)[] students)
    {
        var guardian = new Guardian { Id = 5, FullName = "Nguyễn Văn Nam" };
        foreach (var (id, code) in students)
        {
            guardian.StudentGuardians.Add(new StudentGuardian
            {
                StudentId = id, GuardianId = 5, Relationship = RelationshipTypes.Father,
                Student = new Student { Id = id, StudentCode = code, FullName = "Nguyễn Văn An" }
            });
        }
        return guardian;
    }

    [Fact]
    public void OVR75_FatherOfAnotherStudent_CannotBecomeMother_MessageNamesThatStudent()
    {
        var text = GuardianRelationshipRule.ClashWithStoredLinks(FatherOf((7, "HS700")), RelationshipTypes.Mother, studentIdToSkip: null);

        text.Should().Be("Người giám hộ \"Nguyễn Văn Nam\" được ghi là Bố của học sinh Nguyễn Văn An (HS700), nên không thể là Mẹ "
            + "của học sinh này: một người không thể vừa là Bố vừa là Mẹ. Nếu đây là hai người khác nhau, mỗi người cần một email riêng.");
    }

    [Fact]
    public void OVR75_TheStudentsOwnLink_IsNotCompared()
    {
        GuardianRelationshipRule.ClashWithStoredLinks(FatherOf((7, "HS700")), RelationshipTypes.Mother, studentIdToSkip: 7)
            .Should().BeNull("changing a student's own Bố to Mẹ corrects that link, it does not clash with it");
    }

    [Theory]
    [InlineData(RelationshipTypes.Father)]
    [InlineData(RelationshipTypes.Guardian)]
    [InlineData(RelationshipTypes.Other)]
    public void OVR75_FatherOfAnotherStudent_MayBeFatherOrGuardianHere(RelationshipTypes relationship)
    {
        GuardianRelationshipRule.ClashWithStoredLinks(FatherOf((7, "HS700"), (8, "HS800")), relationship, studentIdToSkip: null)
            .Should().BeNull();
    }
}
