using AttendanceApi.Data;
using AttendanceApi.Dtos;
using AttendanceApi.Infrastructure;
using AttendanceApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AttendanceApi.Controllers;

[Route("api/v1/devices")]
[Authorize(Policy = "Ready")]
[Tags("Devices")]
public class DevicesController : AppControllerBase
{
    private readonly AppDbContext _db;
    public DevicesController(AppDbContext db) => _db = db;

    /// <summary>Bind his phone and save its public key.</summary>
    /// <remarks>
    /// The phone creates an ECDSA P-256 key pair in its secure hardware (protected by fingerprint) and sends the
    /// public key as base64 X.509 SubjectPublicKeyInfo. One phone per employee: to change phone the admin must
    /// call <c>/admin/employees/{id}/reset</c> first.
    /// </remarks>
    [HttpPost("register")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Register(RegisterDeviceRequest req)
    {
        var emp = await LoadCurrentEmployeeAsync(_db);

        if (!string.IsNullOrEmpty(emp.DevicePublicKey))
            throw ApiException.Conflict("A phone is already registered. Ask the admin to reset it.");

        var key = req.PublicKey.Trim();
        if (!Crypto.IsValidPublicKey(key))
            throw ApiException.BadRequest("Invalid public key. Expected a base64 ECDSA P-256 SubjectPublicKeyInfo.");

        emp.DevicePublicKey = key;
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
