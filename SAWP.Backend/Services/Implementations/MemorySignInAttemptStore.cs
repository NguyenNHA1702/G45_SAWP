using Core.Configuration;
using Core.Interfaces;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace Services.Implementations;

/// <summary>
/// OVR-33 (BR-82): the sign-in and link-request counts, kept in the memory of the API process. Each entry expires with
/// its window, and the store holds at most <see cref="SignInLimitOptions.MaxTrackedAddresses"/> entries. The counts are
/// lost when the API restarts, which only shortens a wait. Registered once (singleton) so every request shares it.
/// </summary>
public class MemorySignInAttemptStore : ISignInAttemptStore, IDisposable
{
    // Every entry takes one unit of the cache's size limit
    private const int EntrySize = 1;

    private const string SignInKeyPrefix = "sign-in:";
    private const string LinkRequestKeyPrefix = "link-requests-from-client:";

    private readonly MemoryCache _cache;
    private readonly SignInLimitOptions _options;

    /// <summary>The failed sign-ins of one email address in the current window, and the end of its lock if any.</summary>
    private sealed class SignInCounter
    {
        public int Failures;
        public DateTime? LockedUntilUtc;
    }

    private sealed class RequestCounter
    {
        public int Count;
    }

    public MemorySignInAttemptStore(IOptions<SignInLimitOptions> options)
    {
        _options = options.Value;
        _cache = new MemoryCache(new MemoryCacheOptions { SizeLimit = _options.MaxTrackedAddresses });
    }

    public bool IsLocked(string email)
    {
        var counter = _cache.Get<SignInCounter>(SignInKey(email));
        if (counter == null)
        {
            return false;
        }

        DateTime? lockedUntil;
        lock (counter)
        {
            lockedUntil = counter.LockedUntilUtc;
        }
        if (lockedUntil == null)
        {
            return false;
        }
        return UtcNow() < lockedUntil.Value;
    }

    public void RecordFailedSignIn(string email)
    {
        var key = SignInKey(email);
        var counter = _cache.Get<SignInCounter>(key);
        if (counter == null)
        {
            // The window starts at the first failure; later failures do not extend it
            counter = new SignInCounter();
            var entryOptions = new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(_options.WindowMinutes),
                Size = EntrySize,
            };
            _cache.Set(key, counter, entryOptions);
        }

        bool limitReached = false;
        lock (counter)
        {
            counter.Failures++;
            if (counter.Failures >= _options.MaxFailures && counter.LockedUntilUtc == null)
            {
                counter.LockedUntilUtc = UtcNow().AddMinutes(_options.LockMinutes);
                limitReached = true;
            }
        }

        if (limitReached)
        {
            // Keep the entry for the whole lock, even when the counting window would end sooner
            var lockOptions = new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(_options.LockMinutes),
                Size = EntrySize,
            };
            _cache.Set(key, counter, lockOptions);
        }
    }

    public void ClearFailedSignIns(string email)
    {
        _cache.Remove(SignInKey(email));
    }

    public bool TryCountLinkRequestFromClient(string clientAddress, int maxRequests, TimeSpan window)
    {
        var key = LinkRequestKeyPrefix + clientAddress;
        var counter = _cache.Get<RequestCounter>(key);
        if (counter == null)
        {
            // The window starts at the first request; later requests do not extend it
            counter = new RequestCounter();
            var entryOptions = new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = window,
                Size = EntrySize,
            };
            _cache.Set(key, counter, entryOptions);
        }
        int count = Interlocked.Increment(ref counter.Count);
        return count <= maxRequests;
    }

    public void Dispose()
    {
        _cache.Dispose();
    }

    /// <summary>The key of an email address: trimmed and in lower case, so "An@School.vn " and "an@school.vn" count together.</summary>
    private static string SignInKey(string email)
    {
        return SignInKeyPrefix + email.Trim().ToLowerInvariant();
    }

    private static DateTime UtcNow()
    {
        return DateTime.UtcNow;
    }
}
