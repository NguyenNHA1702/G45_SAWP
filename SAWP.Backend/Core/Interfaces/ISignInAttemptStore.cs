namespace Core.Interfaces;

/// <summary>
/// OVR-33 (BR-82, BR-04): counts failed sign-ins per email address entered, and requests for emailed links per client
/// address. The counts live only as long as their window, so a store kept in memory is enough for one API server;
/// a database table could replace it for several servers.
/// </summary>
public interface ISignInAttemptStore
{
    /// <summary>True while sign-ins with this email address are refused (the limit was reached and the wait is not over).</summary>
    bool IsLocked(string email);

    /// <summary>Counts a failed sign-in for this email address; the address is refused once the limit is reached.</summary>
    void RecordFailedSignIn(string email);

    /// <summary>Forgets the failed sign-ins of this email address (after a successful sign-in).</summary>
    void ClearFailedSignIns(string email);

    /// <summary>
    /// Counts a request for an emailed link from this client address; false once the client has made the allowed
    /// number of requests within the window.
    /// </summary>
    bool TryCountLinkRequestFromClient(string clientAddress, int maxRequests, TimeSpan window);
}
