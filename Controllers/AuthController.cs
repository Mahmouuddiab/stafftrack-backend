using AttendanceApi.Data;
using AttendanceApi.Dtos;
using AttendanceApi.Infrastructure;
using AttendanceApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AttendanceApi.Controllers;

[Route("api/v1/auth")]
[Tags("Auth")]
public class AuthController : AppControllerBase
{
    private readonly AppDbContext _db;
    private readonly TokenService _tokens;

    public AuthController(AppDbContext db, TokenService tokens)
    {
        _db = db;
        _tokens = tokens;
    }

    /// <summary>Log in with employee number and password.</summary>
    /// <remarks>
    /// Returns a JWT. Send it as <c>Authorization: Bearer {token}</c>.
    /// If <c>mustChangePassword</c> is true the employee must call <c>/auth/change-password</c> before anything else.
    /// </remarks>
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LoginResponse), 200)]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest req)
    {
        var number = req.EmployeeNumber.Trim();
        var emp = await _db.Employees.FirstOrDefaultAsync(e => e.EmployeeNumber == number);

        // same message for "no such user" and "wrong password"
        if (emp == null || !BCrypt.Net.BCrypt.Verify(req.Password, emp.PasswordHash))
            throw ApiException.Unauthorized("Invalid employee number or password.");

        if (!emp.IsActive)
            throw ApiException.Forbidden("This account is disabled. Contact the admin.");

        var (token, expires) = _tokens.Create(emp);
        return new LoginResponse(
            token, expires,
            emp.MustChangePassword,
            !string.IsNullOrEmpty(emp.DevicePublicKey),
            new EmployeeInfo(emp.Id, emp.EmployeeNumber, emp.Name, emp.Role));
    }

    /// <summary>Set his own password (required on first login and after an admin reset).</summary>
    [HttpPost("change-password")]
    [Authorize]
    [ProducesResponseType(204)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest req)
    {
        var emp = await LoadCurrentEmployeeAsync(_db);

        if (!BCrypt.Net.BCrypt.Verify(req.CurrentPassword, emp.PasswordHash))
            throw ApiException.BadRequest("Current password is incorrect.");
        if (req.CurrentPassword == req.NewPassword)
            throw ApiException.BadRequest("New password must be different from the current one.");

        emp.PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.NewPassword);
        emp.MustChangePassword = false;
        await _db.SaveChangesAsync();
        return NoContent();
    }
}
