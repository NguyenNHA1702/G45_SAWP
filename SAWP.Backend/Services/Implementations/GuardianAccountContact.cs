using Core.Entities;
using Core.Interfaces;

namespace Services.Implementations;

/// <summary>
/// A Parent account keeps its own copy of the name and phone number of its guardian record. The class roster and the
/// Parent's profile page show that copy, and saving the profile writes it back to the guardian record. So whenever the
/// school changes a guardian record, the copy must change in the same save; otherwise the roster keeps the old phone
/// number and the Parent's next profile save undoes the school's correction.
/// </summary>
internal static class GuardianAccountContact
{
    /// <summary>
    /// Copies the record's name and phone number to its Parent account. Does nothing when the guardian has no account.
    /// The sign-in email is never touched: it changes only through its own confirmation link (BR-69). The caller saves.
    /// </summary>
    public static async Task CopyToAccountAsync(IUnitOfWork unitOfWork, Guardian guardian, CancellationToken ct)
    {
        if (guardian.UserId == null)
        {
            return;
        }

        var account = await unitOfWork.Users.GetByIdAsync(guardian.UserId.Value, ct);
        if (account == null)
        {
            return;
        }

        var sameName = account.FullName == guardian.FullName;
        var samePhone = account.PhoneNumber == guardian.PhoneNumber;
        if (sameName && samePhone)
        {
            return;
        }

        account.FullName = guardian.FullName;
        account.PhoneNumber = guardian.PhoneNumber;
        account.UpdatedAt = DateTime.UtcNow;
        await unitOfWork.Users.UpdateAsync(account, ct);
    }
}
