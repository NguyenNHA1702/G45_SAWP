using Core.Configuration;
using Core.Interfaces;
using Microsoft.Extensions.Options;

namespace Infrastructure.Common;

public class SchoolClock : ISchoolClock
{
    private readonly TimeZoneInfo _schoolTimeZone;
    private long _offsetTicks;

    public SchoolClock(IOptions<SchoolOptions> options)
    {
        try
        {
            _schoolTimeZone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZoneId);
        }
        catch (TimeZoneNotFoundException)
        {
            // Fallback to UTC+7 if system timezone id differences occur
            _schoolTimeZone = TimeZoneInfo.CreateCustomTimeZone("SchoolTZ", TimeSpan.FromHours(7), "SchoolTZ", "SchoolTZ");
        }
    }

    public bool IsOverridden => Interlocked.Read(ref _offsetTicks) != 0;
    public TimeSpan Offset => TimeSpan.FromTicks(Interlocked.Read(ref _offsetTicks));

    public DateTime Now => TimeZoneInfo.ConvertTimeFromUtc(
        DateTime.UtcNow.AddTicks(Interlocked.Read(ref _offsetTicks)),
        _schoolTimeZone);

    public DateTime Today => Now.Date;

    public DateTime UtcNow => DateTime.UtcNow.AddTicks(Interlocked.Read(ref _offsetTicks));

    public DateTime ToSchoolTime(DateTime utc)
    {
        var normalizedUtc = utc.Kind switch
        {
            DateTimeKind.Utc => utc,
            DateTimeKind.Local => utc.ToUniversalTime(),
            _ => DateTime.SpecifyKind(utc, DateTimeKind.Utc)
        };

        return TimeZoneInfo.ConvertTimeFromUtc(normalizedUtc, _schoolTimeZone);
    }

    /// <summary>
    /// Sets a runtime offset so <see cref="Now"/> starts ticking from <paramref name="targetSchoolTime"/>
    /// (interpreted in the school's local timezone). Intended for Development/demo use only.
    /// </summary>
    public void SetSchoolTime(DateTime targetSchoolTime)
    {
        var unspecifiedTarget = DateTime.SpecifyKind(targetSchoolTime, DateTimeKind.Unspecified);
        var realSchoolNow = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, _schoolTimeZone);
        var offset = unspecifiedTarget - realSchoolNow;
        Interlocked.Exchange(ref _offsetTicks, offset.Ticks);
    }

    /// <summary>Resets any runtime clock override back to the real system clock.</summary>
    public void Reset() => Interlocked.Exchange(ref _offsetTicks, 0);
}
