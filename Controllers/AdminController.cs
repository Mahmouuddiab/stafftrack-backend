using AttendanceApi.Data;
using AttendanceApi.Dtos;
using AttendanceApi.Infrastructure;
using AttendanceApi.Models;
using AttendanceApi.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AttendanceApi.Controllers;

[Route("api/v1/admin")]
[Authorize(Policy = "AdminReady")]
[Tags("Admin")]
public class AdminController : AppControllerBase
{
    private readonly AppDbContext _db;
    private readonly AttendanceService _svc;
    private readonly ClockService _clock;

    public AdminController(AppDbContext db, AttendanceService svc, ClockService clock)
    {
        _db = db;
        _svc = svc;
        _clock = clock;
    }

    private static AdminEmployeeDto ToDto(Employee e) => new(
        e.Id, e.EmployeeNumber, e.Name, e.Role, e.IsActive,
        !string.IsNullOrEmpty(e.DevicePublicKey), e.MustChangePassword);

    private static string NormalizeRole(string? role)
    {
        if (string.IsNullOrWhiteSpace(role)) return Roles.Employee;
        if (role.Equals(Roles.Admin, StringComparison.OrdinalIgnoreCase)) return Roles.Admin;
        if (role.Equals(Roles.Employee, StringComparison.OrdinalIgnoreCase)) return Roles.Employee;
        throw ApiException.BadRequest("Role must be 'Employee' or 'Admin'.");
    }

    // ------------------------------------------------------------ employees
    /// <summary>Admin lists employees.</summary>
    [HttpGet("employees")]
    [ProducesResponseType(typeof(List<AdminEmployeeDto>), 200)]
    public async Task<ActionResult<List<AdminEmployeeDto>>> ListEmployees()
    {
        var list = await _db.Employees.AsNoTracking().OrderBy(e => e.EmployeeNumber).ToListAsync();
        return list.Select(ToDto).ToList();
    }

    /// <summary>Admin adds an employee (gives him a number and a first password).</summary>
    /// <remarks>The employee will be forced to change this password on first login.</remarks>
    [HttpPost("employees")]
    [ProducesResponseType(typeof(AdminEmployeeDto), 201)]
    public async Task<ActionResult<AdminEmployeeDto>> CreateEmployee(CreateEmployeeRequest req)
    {
        var number = req.EmployeeNumber.Trim();
        if (number.Length == 0) throw ApiException.BadRequest("Employee number is required.");

        if (await _db.Employees.AnyAsync(e => e.EmployeeNumber == number))
            throw ApiException.Conflict($"Employee number '{number}' already exists.");

        var emp = new Employee
        {
            EmployeeNumber = number,
            Name = req.Name.Trim(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password),
            Role = NormalizeRole(req.Role),
            IsActive = true,
            MustChangePassword = true
        };
        _db.Employees.Add(emp);
        await _db.SaveChangesAsync();

        return Created($"api/v1/admin/employees/{emp.Id}", ToDto(emp));
    }

    /// <summary>Admin edits or deactivates an employee.</summary>
    [HttpPut("employees/{id:int}")]
    [ProducesResponseType(typeof(AdminEmployeeDto), 200)]
    public async Task<ActionResult<AdminEmployeeDto>> UpdateEmployee(int id, UpdateEmployeeRequest req)
    {
        var emp = await _db.Employees.FirstOrDefaultAsync(e => e.Id == id)
                  ?? throw ApiException.NotFound("Employee not found.");

        var newRole = string.IsNullOrWhiteSpace(req.Role) ? emp.Role : NormalizeRole(req.Role);

        if (id == CurrentEmployeeId && (!req.IsActive || newRole != Roles.Admin))
            throw ApiException.BadRequest("You cannot deactivate or demote your own admin account.");

        emp.Name = req.Name.Trim();
        emp.IsActive = req.IsActive;
        emp.Role = newRole;
        await _db.SaveChangesAsync();
        return ToDto(emp);
    }

    /// <summary>Admin resets his password and phone.</summary>
    /// <remarks>
    /// Sets a new temporary password (random if not supplied), removes the registered phone and forces a password
    /// change on next login. The temporary password is returned once; give it to the employee.
    /// </remarks>
    [HttpPost("employees/{id:int}/reset")]
    [ProducesResponseType(typeof(ResetEmployeeResponse), 200)]
    public async Task<ActionResult<ResetEmployeeResponse>> ResetEmployee(int id, [FromBody] ResetEmployeeRequest? req)
    {
        var emp = await _db.Employees.FirstOrDefaultAsync(e => e.Id == id)
                  ?? throw ApiException.NotFound("Employee not found.");

        var temp = string.IsNullOrWhiteSpace(req?.NewPassword) ? Crypto.TemporaryPassword() : req!.NewPassword!;
        emp.PasswordHash = BCrypt.Net.BCrypt.HashPassword(temp);
        emp.DevicePublicKey = null;
        emp.MustChangePassword = true;

        // invalidate any code he still holds
        await _db.Challenges.Where(c => c.EmployeeId == id && !c.Used).ExecuteUpdateAsync(s => s.SetProperty(c => c.Used, true));
        await _db.SaveChangesAsync();

        return new ResetEmployeeResponse(temp);
    }

    // ------------------------------------------------------------ attendance report
    /// <summary>Admin sees who came, who is late and who is absent, by date.</summary>
    /// <param name="date">Office-local date (default: today).</param>
    /// <param name="status">Optional filter: Present (on time), Late, Absent.</param>
    [HttpGet("attendance")]
    [ProducesResponseType(typeof(AdminAttendanceResponse), 200)]
    public async Task<ActionResult<AdminAttendanceResponse>> Attendance([FromQuery] DateOnly? date, [FromQuery] string? status)
        => await _svc.DailyReportAsync(date ?? _clock.Today, status);

    // ------------------------------------------------------------ settings (extra, not in the PDF plan)
    /// <summary>Read work hours, grace minutes and office location.</summary>
    [HttpGet("settings")]
    [ProducesResponseType(typeof(SettingsDto), 200)]
    public async Task<ActionResult<SettingsDto>> GetSettings()
    {
        var s = await _svc.GetSettingsAsync();
        return new SettingsDto
        {
            WorkStart = s.WorkStart, WorkEnd = s.WorkEnd, GraceMinutes = s.GraceMinutes,
            OfficeLat = s.OfficeLat, OfficeLng = s.OfficeLng, RadiusM = s.RadiusM
        };
    }

    /// <summary>Change work hours, grace minutes and office location / radius.</summary>
    [HttpPut("settings")]
    [ProducesResponseType(typeof(SettingsDto), 200)]
    public async Task<ActionResult<SettingsDto>> UpdateSettings(SettingsDto req)
    {
        if (req.WorkStart >= req.WorkEnd)
            throw ApiException.BadRequest("Work start must be before work end.");

        var s = await _db.Settings.FirstOrDefaultAsync(x => x.Id == 1)
                ?? throw new ApiException(500, "Settings row is missing in the database.");
        s.WorkStart = req.WorkStart;
        s.WorkEnd = req.WorkEnd;
        s.GraceMinutes = req.GraceMinutes;
        s.OfficeLat = req.OfficeLat;
        s.OfficeLng = req.OfficeLng;
        s.RadiusM = req.RadiusM;
        await _db.SaveChangesAsync();
        return req;
    }
}
