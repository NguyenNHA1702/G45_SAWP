namespace Core.Interfaces;

public interface ISchoolClock
{
    DateTime Now { get; }
    DateTime Today { get; }

    /// <summary>The instant of <see cref="Now"/> in UTC (the real time unless the Development clock was moved).</summary>
    DateTime UtcNow { get; }
    DateTime ToSchoolTime(DateTime utc);
}
