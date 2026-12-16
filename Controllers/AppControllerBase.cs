using System.IdentityModel.Tokens.Jwt;
using AttendanceApi.Data;
using AttendanceApi.Infrastructure;
using AttendanceApi.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AttendanceApi.Controllers;

[ApiController]
[Produces("application/json")]
public abstract class AppControllerBase : ControllerBase
{
    /// <summary>Id of the logged-in employee (from the JWT "sub" claim).</summary>
    protected int CurrentEmployeeId
    {
        get
        {
            var sub = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
            return int.TryParse(sub, out var id) ? id : throw ApiException.Unauthorized("Invalid token.");
        }
    }

    protected async Task<Employee> LoadCurrentEmployeeAsync(AppDbContext db)
    {
        var id = CurrentEmployeeId;
        return await db.Employees.FirstOrDefaultAsync(e => e.Id == id && e.IsActive)
               ?? throw ApiException.Unauthorized("Account not found or disabled.");
    }
}
