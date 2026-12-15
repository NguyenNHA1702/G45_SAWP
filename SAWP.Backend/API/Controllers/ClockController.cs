using System.Globalization;
using Core.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

/// <summary>
/// The server's time, so that the web client does not depend on the clock or the time zone of the user's device.
/// Read only and open to everyone (the sign-in pages need it too); moving the clock stays in <see cref="DevClockController"/>.
/// </summary>
[ApiController]
[Route("api/clock")]
[AllowAnonymous]
public class ClockController : ControllerBase
{
    private readonly ISchoolClock _clock;

    public ClockController(ISchoolClock clock)
    {
        _clock = clock;
    }

    [HttpGet]
    public IActionResult Get()
    {
        var utcNow = _clock.UtcNow;
        var schoolUtcOffset = _clock.ToSchoolTime(utcNow) - utcNow;

        return Ok(new
        {
            utcNow = utcNow.ToString("O", CultureInfo.InvariantCulture),
            utcOffsetMinutes = (int)Math.Round(schoolUtcOffset.TotalMinutes)
        });
    }
}
