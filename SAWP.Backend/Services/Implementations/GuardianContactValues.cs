using Core.Entities;

namespace Services.Implementations;

/// <summary>
/// The contact details of a guardian record as the <c>GuardianContactUpdate</c> audit entry stores them. Two values are
/// equal when every field is equal, so a change is detected by comparing the values before and after.
/// </summary>
internal sealed record GuardianContactValues(string FullName, string? PhoneNumber, string? Email, string? Occupation, string? Address)
{
    public static GuardianContactValues Of(Guardian guardian)
    {
        return new GuardianContactValues(guardian.FullName, guardian.PhoneNumber, guardian.Email, guardian.Occupation, guardian.Address);
    }
}
