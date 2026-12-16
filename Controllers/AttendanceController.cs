using AttendanceApi.Data;
using AttendanceApi.Dtos;
using AttendanceApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AttendanceApi.Controllers;

[Route("api/v1/attendance")]
[Authorize(Policy = "Ready")]
[Tags("Attendance")]
public class AttendanceController : AppControllerBase
{
    private readonly AppDbContext _db;
    private readonly AttendanceService _svc;

    public AttendanceController(AppDbContext db, AttendanceService svc)
    {
        _db = db;
        _svc = svc;
    }

    /// <summary>Get a one-time code to sign.</summary>
    /// <remarks>
    /// The phone asks the user for his fingerprint, which unlocks the private key, and signs the returned
    /// <c>nonce</c> (UTF-8 bytes, ECDSA SHA-256). The code expires after about 2 minutes and works only once.
    /// </remarks>
    [HttpPost("challenge")]
    [ProducesResponseType(typeof(ChallengeResponse), 200)]
    public async Task<ActionResult<ChallengeResponse>> GetChallenge()
    {
        var emp = await LoadCurrentEmployeeAsync(_db);
        return await _svc.CreateChallengeAsync(emp);
    }

    /// <summary>Record arrival.</summary>
    /// <remarks>
    /// Checks: signed one-time code, phone location within the office radius (server side), not a weekend,
    /// not already checked in. Marked late if after work start + grace (09:15 by default).
    /// </remarks>
    [HttpPost("check-in")]
    [ProducesResponseType(typeof(AttendanceActionResult), 200)]
    public async Task<ActionResult<AttendanceActionResult>> CheckIn(AttendanceActionRequest req)
    {
        var emp = await LoadCurrentEmployeeAsync(_db);
        return await _svc.CheckInAsync(emp, req);
    }

    /// <summary>Record leaving.</summary>
    /// <remarks>Same checks as check-in. Marked early leave if before work end (18:00 by default).</remarks>
    [HttpPost("check-out")]
    [ProducesResponseType(typeof(AttendanceActionResult), 200)]
    public async Task<ActionResult<AttendanceActionResult>> CheckOut(AttendanceActionRequest req)
    {
        var emp = await LoadCurrentEmployeeAsync(_db);
        return await _svc.CheckOutAsync(emp, req);
    }

    /// <summary>Employee sees his own history.</summary>
    /// <param name="from">Start date (default: 30 days before <paramref name="to"/>).</param>
    /// <param name="to">End date (default: today, office time).</param>
    [HttpGet("me")]
    [ProducesResponseType(typeof(List<AttendanceItem>), 200)]
    public async Task<ActionResult<List<AttendanceItem>>> Me([FromQuery] DateOnly? from, [FromQuery] DateOnly? to)
        => await _svc.MyHistoryAsync(CurrentEmployeeId, from, to);
}
