using System.ComponentModel.DataAnnotations;

namespace AttendanceApi.Dtos;

// =====================  REQUESTS  =====================

public class LoginRequest
{
    [Required] public string EmployeeNumber { get; set; } = "";
    [Required] public string Password { get; set; } = "";
}

public class ChangePasswordRequest
{
    [Required] public string CurrentPassword { get; set; } = "";
    [Required, MinLength(6), MaxLength(100)] public string NewPassword { get; set; } = "";
}

public class RegisterDeviceRequest
{
    /// <summary>Base64 X.509 SubjectPublicKeyInfo of an ECDSA P-256 public key created on the phone.</summary>
    [Required] public string PublicKey { get; set; } = "";
}

public class AttendanceActionRequest
{
    /// <summary>The nonce received from /attendance/challenge.</summary>
    [Required] public string Nonce { get; set; } = "";

    /// <summary>Base64 ECDSA (SHA-256) signature of the UTF-8 bytes of the nonce string.</summary>
    [Required] public string Signature { get; set; } = "";

    [Range(-90, 90)] public double Latitude { get; set; }
    [Range(-180, 180)] public double Longitude { get; set; }
}

public class CreateEmployeeRequest
{
    [Required, MaxLength(50)] public string EmployeeNumber { get; set; } = "";
    [Required, MaxLength(200)] public string Name { get; set; } = "";
    [Required, MinLength(6), MaxLength(100)] public string Password { get; set; } = "";

    /// <summary>"Employee" (default) or "Admin".</summary>
    public string? Role { get; set; }
}

public class UpdateEmployeeRequest
{
    [Required, MaxLength(200)] public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;

    /// <summary>"Employee" or "Admin". Leave empty to keep the current role.</summary>
    public string? Role { get; set; }
}

public class ResetEmployeeRequest
{
    /// <summary>Optional. If empty, a random temporary password is generated.</summary>
    [MinLength(6), MaxLength(100)] public string? NewPassword { get; set; }
}

/// <summary>Used for both reading and updating the settings row.</summary>
public class SettingsDto
{
    /// <example>09:00:00</example>
    public TimeSpan WorkStart { get; set; }
    /// <example>18:00:00</example>
    public TimeSpan WorkEnd { get; set; }
    [Range(0, 240)] public int GraceMinutes { get; set; }
    [Range(-90, 90)] public double OfficeLat { get; set; }
    [Range(-180, 180)] public double OfficeLng { get; set; }
    [Range(10, 50000)] public int RadiusM { get; set; }
}

// =====================  RESPONSES  =====================

public record EmployeeInfo(int Id, string EmployeeNumber, string Name, string Role);

public record LoginResponse(
    string Token,
    DateTime ExpiresAtUtc,
    bool MustChangePassword,
    bool DeviceRegistered,
    EmployeeInfo Employee);

public record ChallengeResponse(string Nonce, DateTime ExpiresAtUtc);

public record AttendanceItem(
    int Id,
    DateOnly WorkDate,
    DateTimeOffset? CheckIn,
    DateTimeOffset? CheckOut,
    bool IsLate,
    bool IsEarlyLeave);

public record AdminEmployeeDto(
    int Id,
    string EmployeeNumber,
    string Name,
    string Role,
    bool IsActive,
    bool DeviceRegistered,
    bool MustChangePassword);

public record ResetEmployeeResponse(string TemporaryPassword);

public record AdminAttendanceRow(
    int EmployeeId,
    string EmployeeNumber,
    string Name,
    string Status, // Present | Late | Absent
    DateTimeOffset? CheckIn,
    DateTimeOffset? CheckOut,
    bool IsLate,
    bool IsEarlyLeave);

public record AdminAttendanceResponse(
    DateOnly Date,
    bool IsWeekend,
    int Total,
    int Present,
    int Late,
    int Absent,
    List<AdminAttendanceRow> Items);

public record AttendanceActionResult(string Message, DateTimeOffset Time, bool IsLate, bool IsEarlyLeave, double DistanceMeters);
