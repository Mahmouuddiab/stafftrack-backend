using AttendanceApi.Models;
using Microsoft.EntityFrameworkCore;

namespace AttendanceApi.Data;

public static class DbInitializer
{
    /// <summary>
    /// Creates the tables when the database is empty (Database:AutoCreate) and seeds
    /// the settings row and the first admin account. Safe to run on every start.
    /// </summary>
    public static async Task InitializeAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var cfg = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var log = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbInitializer");

        try
        {
            if (cfg.GetValue("Database:AutoCreate", true))
                await db.Database.EnsureCreatedAsync();

            // ---- settings (single row)
            if (!await db.Settings.AnyAsync(s => s.Id == 1))
            {
                db.Settings.Add(new Setting
                {
                    Id = 1,
                    WorkStart = new TimeSpan(9, 0, 0),
                    WorkEnd = new TimeSpan(18, 0, 0),
                    GraceMinutes = 15,
                    OfficeLat = cfg.GetValue("Seed:Office:Lat", 24.7136),
                    OfficeLng = cfg.GetValue("Seed:Office:Lng", 46.6753),
                    RadiusM = cfg.GetValue("Seed:Office:RadiusM", 1000)
                });
                await db.SaveChangesAsync();
                log.LogInformation("Seeded default settings.");
            }

            // ---- first admin
            if (!await db.Employees.AnyAsync(e => e.Role == Roles.Admin))
            {
                var number = cfg["Seed:AdminEmployeeNumber"] ?? "admin";
                var password = cfg["Seed:AdminPassword"] ?? "Admin@12345";
                db.Employees.Add(new Employee
                {
                    EmployeeNumber = number,
                    Name = cfg["Seed:AdminName"] ?? "System Admin",
                    PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
                    Role = Roles.Admin,
                    IsActive = true,
                    MustChangePassword = true
                });
                await db.SaveChangesAsync();
                log.LogWarning("Seeded first admin '{Number}'. Log in and change the password immediately.", number);
            }
        }
        catch (Exception ex)
        {
            // Keep the app (and Swagger) running so the problem is visible instead of a silent crash.
            log.LogError(ex, "Database initialization failed. Check ConnectionStrings:DefaultConnection and Database:ServerVersion.");
        }
    }
}
