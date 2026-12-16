namespace AttendanceApi.Models;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Employee = "Employee";
}

/// <summary>Table: employees</summary>
public class Employee
{
    public int Id { get; set; }
    public string EmployeeNumber { get; set; } = "";
    public string Name { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = Roles.Employee;

    /// <summary>Base64 X.509 SubjectPublicKeyInfo (ECDSA P-256) of the key stored on the phone.</summary>
    public string? DevicePublicKey { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>True until the employee sets his own password (first login / after admin reset).</summary>
    public bool MustChangePassword { get; set; } = true;
}

/// <summary>Table: attendance (one row per employee per day)</summary>
public class AttendanceRecord
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public Employee? Employee { get; set; }

    /// <summary>Local (office time zone) calendar date.</summary>
    public DateOnly WorkDate { get; set; }

    /// <summary>Stored in UTC.</summary>
    public DateTime? CheckIn { get; set; }

    /// <summary>Stored in UTC.</summary>
    public DateTime? CheckOut { get; set; }

    public bool IsLate { get; set; }
    public bool IsEarlyLeave { get; set; }
}

/// <summary>Table: challenges (one-time codes the phone must sign)</summary>
public class Challenge
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public string Nonce { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    public bool Used { get; set; }
}

/// <summary>Table: settings (single row, Id = 1)</summary>
public class Setting
{
    public int Id { get; set; } = 1;
    public TimeSpan WorkStart { get; set; } = new(9, 0, 0);
    public TimeSpan WorkEnd { get; set; } = new(18, 0, 0);
    public int GraceMinutes { get; set; } = 15;
    public double OfficeLat { get; set; }
    public double OfficeLng { get; set; }
    public int RadiusM { get; set; } = 1000;
}
