using System.Globalization;
using Core.Interfaces;
using Infrastructure.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// Development-only endpoint to inspect, override, or reset the backend <see cref="SchoolClock"/> at runtime.
/// Returns 404 outside Development unless Demo:AllowClockOverride is explicitly enabled.
/// </summary>
[ApiController]
[Route("api/dev/clock")]
[AllowAnonymous]
public class DevClockController : ControllerBase
{
    private readonly ISchoolClock _clock;
    private readonly IWebHostEnvironment _env;
    private readonly IConfiguration _config;

    public DevClockController(ISchoolClock clock, IWebHostEnvironment env, IConfiguration config)
    {
        _clock = clock;
        _env = env;
        _config = config;
    }

    private bool IsEnabled =>
        _env.IsDevelopment() || _config.GetValue<bool>("Demo:AllowClockOverride");

    [HttpGet]
    public IActionResult Get()
    {
        if (!IsEnabled) return NotFound();
        return Ok(BuildState());
    }

    [HttpPost]
    public IActionResult Set([FromBody] SetDevClockRequest request)
    {
        if (!IsEnabled) return NotFound();
        if (_clock is not SchoolClock sc)
            return StatusCode(StatusCodes.Status500InternalServerError, new { message = "SchoolClock implementation does not support runtime override." });

        DateTime target;
        if (!string.IsNullOrWhiteSpace(request.SchoolTime))
        {
            if (!DateTime.TryParse(request.SchoolTime, CultureInfo.InvariantCulture, DateTimeStyles.None, out target))
                return BadRequest(new { message = "Invalid schoolTime format. Use ISO e.g. 2026-12-01T08:10:00." });
        }
        else if (!string.IsNullOrWhiteSpace(request.Date) || !string.IsNullOrWhiteSpace(request.Time))
        {
            var dateStr = string.IsNullOrWhiteSpace(request.Date) ? sc.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : request.Date.Trim();
            var timeStr = string.IsNullOrWhiteSpace(request.Time) ? sc.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture) : request.Time.Trim();
            if (!DateTime.TryParse($"{dateStr}T{timeStr}", CultureInfo.InvariantCulture, DateTimeStyles.None, out target))
                return BadRequest(new { message = "Invalid date/time format. Use date=yyyy-MM-dd and time=HH:mm[:ss]." });
        }
        else
        {
            return BadRequest(new { message = "Provide schoolTime or date/time." });
        }

        sc.SetSchoolTime(target);
        return Ok(BuildState());
    }

    [HttpDelete]
    [HttpPost("reset")]
    public IActionResult Reset()
    {
        if (!IsEnabled) return NotFound();
        if (_clock is SchoolClock sc)
        {
            sc.Reset();
        }
        return Ok(BuildState());
    }

    private object BuildState()
    {
        var sc = _clock as SchoolClock;
        var now = _clock.Now;
        var offsetSeconds = sc != null ? Math.Round(sc.Offset.TotalSeconds, 3) : 0;
        return new
        {
            schoolNow = now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture),
            schoolToday = _clock.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            utcNow = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            isOverridden = sc?.IsOverridden ?? false,
            offsetSeconds
        };
    }
}

public class SetDevClockRequest
{
    public string? SchoolTime { get; set; }
    public string? Date { get; set; }
    public string? Time { get; set; }
}
