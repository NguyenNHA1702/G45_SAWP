namespace Core.Enums;

// The numbers of these enums are stored in the database. Numbers of removed values are never reused.

/// <summary>Where the guardian rows of a creation of Parent accounts came from (UC-67 step 1).</summary>
public enum AccountRequestSource
{
    Manual = 1,
    Import = 2
}

/// <summary>
/// Outcome of one guardian row of a creation of Parent accounts (UC-67, BR-67).
/// Numbers 1 (Waiting), 4 (Rejected) and 6 (Closed) belonged to the removed approval step (OVR-25).
/// </summary>
public enum AccountRequestItemStatus
{
    /// <summary>The account exists and is waiting for its holder to set a password.</summary>
    AccountCreated = 2,

    /// <summary>The holder has set the password. Shown from the account's status; never stored.</summary>
    Active = 3,

    /// <summary>No account was created for this row; <see cref="Entities.AccountRequestItem.Reason"/> says why.</summary>
    NotCreated = 5,

    /// <summary>The account was created but its activation email could not be sent (UC-67 E3).</summary>
    EmailFailed = 7
}

/// <summary>
/// Result of the automatic checks on one guardian row (UC-67 step 3, E1, BR-64, BR-68, BR-76).
/// Number 3 (in an unprocessed request) belonged to the removed approval step (OVR-25).
/// </summary>
public enum AccountRequestCheckResult
{
    Passed = 1,
    AlreadyHasAccount = 2,
    MissingEmail = 4,
    InvalidEmail = 5,
    EmailOfStaffAccount = 6,
    EmailInUse = 7,

    /// <summary>The same email address is selected twice.</summary>
    DuplicateInRequest = 8,

    /// <summary>The guardian does not manage any student in the app (BR-76).</summary>
    NoManagedStudent = 9
}
