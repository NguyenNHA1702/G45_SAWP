using API.Extensions;
using Core.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Services.Interfaces;

namespace API.Controllers;

/// <summary>
/// UC-67 Create Parent Accounts (OVR-25): Office Staff create Parent accounts directly from guardian records; there is
/// no request and no approval. The System Administrator reads the list of created accounts. Also the Parent email
/// change requests (BR-69).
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

    // ---- Parent Email Change Requests (Office Staff -> Admin review, BR-69) ----

    [HttpGet("guardians-with-account/paged")]
    [Authorize(Roles = "OfficeStaff")]
    public async Task<IActionResult> GuardiansWithAccountPaged(
        [FromQuery] string? search,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default)
        => ToActionResult(await _service.GetGuardiansWithAccountPagedAsync(search, pageIndex, pageSize, ct));

    [HttpPost("email-change")]
    [Authorize(Roles = "OfficeStaff")]
    public async Task<IActionResult> CreateEmailChange([FromBody] CreateEmailChangeRequestDto request, CancellationToken ct)
        => ToActionResult(await _service.CreateEmailChangeRequestAsync(User.GetRequiredUserId(), request, ct));

    [HttpGet("email-change/mine")]
    [Authorize(Roles = "OfficeStaff")]
    public async Task<IActionResult> MyEmailChangeRequests(
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
        => ToActionResult(await _service.GetMyEmailChangeRequestsPagedAsync(User.GetRequiredUserId(), pageIndex, pageSize, ct));

    [HttpGet("email-change/review")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ReviewEmailChangeRequests(
        [FromQuery] string? status,
        [FromQuery] string? search,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
        => ToActionResult(await _service.GetEmailChangeRequestsForReviewPagedAsync(status, search, pageIndex, pageSize, ct));

    [HttpPost("email-change/{id:int}/decide")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DecideEmailChange(int id, [FromBody] DecideEmailChangeRequestDto decision, CancellationToken ct)
        => ToActionResult(await _service.DecideEmailChangeRequestAsync(User.GetRequiredUserId(), id, decision, ct));

    [HttpPost("email-change/{id:int}/resend")]
    [Authorize(Roles = "OfficeStaff,Admin")]
    public async Task<IActionResult> ResendEmailChange(int id, CancellationToken ct)
        => ToActionResult(await _service.ResendEmailChangeLinkAsync(User.GetRequiredUserId(), id, ct));
}
