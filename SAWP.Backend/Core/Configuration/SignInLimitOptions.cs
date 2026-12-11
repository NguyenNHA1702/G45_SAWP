namespace Core.Configuration;

/// <summary>
/// OVR-33 (BR-82): the limit on failed sign-ins per email address entered. After <see cref="MaxFailures"/> failed
/// sign-ins within <see cref="WindowMinutes"/>, every sign-in with that address is refused for
/// <see cref="LockMinutes"/>, also with the correct password (MSG332).
/// </summary>
public class SignInLimitOptions
{
    public const string SectionName = "SignInLimit";

    /// <summary>Failed sign-ins allowed for one email address within the window before it is refused.</summary>
    public int MaxFailures { get; set; } = 5;

    /// <summary>The window in which failures are counted; it starts at the first failure.</summary>
    public int WindowMinutes { get; set; } = 15;

    /// <summary>How long an email address is refused once the limit is reached.</summary>
    public int LockMinutes { get; set; } = 15;

    /// <summary>
    /// The most email addresses (and client addresses) the store keeps counts for at once. A flood of made-up addresses
    /// cannot use up the server's memory: once the store is full, the oldest counts are dropped first.
    /// </summary>
    public int MaxTrackedAddresses { get; set; } = 100_000;
}
