using API.Extensions;
using Core.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Services.Interfaces;

namespace API.Controllers;

/// <summary>
/// UC-67 Create Parent Accounts (OVR-25): Office Staff create Parent accounts directly from guardian records; there is
/// no request and no approval. The System Administrator reads the list of created accounts. Office Staff also change
/// a Parent account's email, with no review (BR-69, UC-11 A2, OVR-21).
/// </summary>
[ApiController]
[Route("api/account-requests")]
[Authorize]
public class AccountRequestsController : BaseApiController
{
    private readonly IAccountRequestService _service;

    public AccountRequestsController(IAccountRequestService service)
    {
        _service = service;
    }

    // ---- Office Staff (UC-67) ----

    /// <summary>Paged guardian records without an account, with the result of the checks (UC-67 step 2).</summary>
    [HttpGet("guardians-without-account/paged")]
    [Authorize(Roles = "OfficeStaff")]
    public async Task<IActionResult> GuardiansWithoutAccountPaged(
        [FromQuery] string? search,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default)
        => ToActionResult(await _service.GetGuardiansWithoutAccountPagedAsync(search, pageIndex, pageSize, ct));

    /// <summary>Checks the selected guardians before Office Staff confirm (UC-67 step 3, E1).</summary>
    [HttpPost("check")]
    [Authorize(Roles = "OfficeStaff")]
    public async Task<IActionResult> Check([FromBody] CheckAccountRequestRowsDto request, CancellationToken ct)
        => ToActionResult(await _service.CheckRowsAsync(request.GuardianIds, ct));

    /// <summary>Creates the Parent accounts, each row on its own (UC-67 steps 4-6, BR-67, MSG60).</summary>
    [HttpPost]
    [Authorize(Roles = "OfficeStaff")]
    public async Task<IActionResult> Create([FromBody] CreateParentAccountsDto request, CancellationToken ct)
        => ToActionResult(await _service.CreateParentAccountsAsync(User.GetRequiredUserId(), request, ct));

    /// <summary>Resends the activation link, optionally to a corrected email (UC-67 A2, UC-11 A1).</summary>
    [HttpPost("items/{itemId:int}/resend-activation")]
    [Authorize(Roles = "OfficeStaff")]
    public async Task<IActionResult> ResendActivation(int itemId, [FromBody] ResendActivationDto request, CancellationToken ct)
        => ToActionResult(await _service.ResendActivationAsync(User.GetRequiredUserId(), itemId, request, ct));

    // ---- Created accounts: Office Staff see their own rows (UC-67 A1), the System Administrator every row ----

    /// <summary>The Parent accounts created through UC-67, newest first. Read only for the System Administrator.</summary>
    [HttpGet("created/paged")]
    [Authorize(Roles = "OfficeStaff,Admin")]
    public async Task<IActionResult> CreatedPaged(
        [FromQuery] string? search,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        int? createdByUserId = null;
        if (!User.IsInRole("Admin"))
        {
            createdByUserId = User.GetRequiredUserId();
        }
        return ToActionResult(await _service.GetCreatedAccountsPagedAsync(createdByUserId, search, pageIndex, pageSize, ct));
    }

    // ---- Office Staff change a Parent account's email, with no review (UC-11 A2, BR-69, OVR-21) ----

    /// <summary>Parent accounts with their guardian record and a pending new email, if any.</summary>
    [HttpGet("guardians-with-account/paged")]
    [Authorize(Roles = "OfficeStaff")]
    public async Task<IActionResult> GuardiansWithAccountPaged(
        [FromQuery] string? search,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default)
        => ToActionResult(await _service.GetGuardiansWithAccountPagedAsync(search, pageIndex, pageSize, ct));

    /// <summary>Sends the confirmation link to the new address; the change takes effect when the link is opened.</summary>
    [HttpPost("email-change")]
    [Authorize(Roles = "OfficeStaff")]
    public async Task<IActionResult> ChangeParentEmail([FromBody] ChangeParentEmailDto request, CancellationToken ct)
        => ToActionResult(await _service.ChangeParentEmailAsync(User.GetRequiredUserId(), request, ct));
}
