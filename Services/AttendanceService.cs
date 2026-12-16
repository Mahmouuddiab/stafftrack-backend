using AttendanceApi.Data;
using AttendanceApi.Dtos;
using AttendanceApi.Infrastructure;
using AttendanceApi.Models;
using Microsoft.EntityFrameworkCore;

namespace AttendanceApi.Services;

public class AttendanceService
{
    private readonly AppDbContext _db;
    private readonly ClockService _clock;
    private readonly int _challengeSeconds;

    public AttendanceService(AppDbContext db, ClockService clock, IConfiguration cfg)
    {
        _db = db;
        _clock = clock;
        _challengeSeconds = int.TryParse(cfg["App:ChallengeSeconds"], out var s) ? s : 120;
    }

    public async Task<Setting> GetSettingsAsync()
    {
        var s = await _db.Settings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == 1);
        return s ?? throw new ApiException(500, "Settings row is missing in the database.");
    }

    // ------------------------------------------------------------ challenge
    public async Task<ChallengeResponse> CreateChallengeAsync(Employee emp)
    {
        if (string.IsNullOrEmpty(emp.DevicePublicKey))
            throw ApiException.Conflict("No phone is registered for this employee. Register the device first.");

        var now = _clock.UtcNow;

        // housekeeping: remove this employee's used / expired codes
        await _db.Challenges
            .Where(c => c.EmployeeId == emp.Id && (c.Used || c.ExpiresAt < now))
            .ExecuteDeleteAsync();

        var ch = new Challenge
        {
            EmployeeId = emp.Id,
            Nonce = Crypto.RandomToken(),
            ExpiresAt = now.AddSeconds(_challengeSeconds),
            Used = false
        };
        _db.Challenges.Add(ch);
        await _db.SaveChangesAsync();

        return new ChallengeResponse(ch.Nonce, ch.ExpiresAt);
    }

    // ------------------------------------------------------------ check-in
    public async Task<AttendanceActionResult> CheckInAsync(Employee emp, AttendanceActionRequest req)
    {
        var settings = await GetSettingsAsync();
        var nowUtc = _clock.UtcNow;
        var local = _clock.ToLocal(nowUtc);
        var today = DateOnly.FromDateTime(local);

        if (_clock.IsWeekend(today))
            throw ApiException.BadRequest("Today is a weekend. Check-in is not allowed.");

        var existing = await _db.Attendance.FirstOrDefaultAsync(a => a.EmployeeId == emp.Id && a.WorkDate == today);
        if (existing?.CheckIn != null)
            throw ApiException.Conflict("You have already checked in today.");

        var distance = await VerifyProofAsync(emp, req, settings);

        var lateAfter = settings.WorkStart + TimeSpan.FromMinutes(settings.GraceMinutes);
        var isLate = local.TimeOfDay > lateAfter;

        var rec = new AttendanceRecord
        {
            EmployeeId = emp.Id,
            WorkDate = today,
            CheckIn = nowUtc,
            IsLate = isLate
        };
        _db.Attendance.Add(rec);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // unique (employee_id, work_date) hit by a double tap
            throw ApiException.Conflict("You have already checked in today.");
        }

        return new AttendanceActionResult(
            isLate ? "Checked in (late)." : "Checked in.",
            _clock.ToLocalOffset(nowUtc), isLate, false, Math.Round(distance));
    }

    // ------------------------------------------------------------ check-out
    public async Task<AttendanceActionResult> CheckOutAsync(Employee emp, AttendanceActionRequest req)
    {
        var settings = await GetSettingsAsync();
        var nowUtc = _clock.UtcNow;
        var local = _clock.ToLocal(nowUtc);
        var today = DateOnly.FromDateTime(local);

        var rec = await _db.Attendance.FirstOrDefaultAsync(a => a.EmployeeId == emp.Id && a.WorkDate == today);
        if (rec?.CheckIn == null)
            throw ApiException.BadRequest("You have not checked in today.");
        if (rec.CheckOut != null)
            throw ApiException.Conflict("You have already checked out today.");

        var distance = await VerifyProofAsync(emp, req, settings);

        var early = local.TimeOfDay < settings.WorkEnd;
        rec.CheckOut = nowUtc;
        rec.IsEarlyLeave = early;
        await _db.SaveChangesAsync();

        return new AttendanceActionResult(
            early ? "Checked out (early leave)." : "Checked out.",
            _clock.ToLocalOffset(nowUtc), rec.IsLate, early, Math.Round(distance));
    }

    /// <summary>
    /// Fingerprint proof + location check. Returns the distance from the office in meters.
    /// 1) the one-time code must belong to this employee, be unused and not expired (and is burned immediately)
    /// 2) the signature must match the public key registered for his phone
    /// 3) the phone must be within the allowed radius of the office
    /// </summary>
    private async Task<double> VerifyProofAsync(Employee emp, AttendanceActionRequest req, Setting settings)
    {
        if (string.IsNullOrEmpty(emp.DevicePublicKey))
            throw ApiException.Conflict("No phone is registered for this employee. Register the device first.");

        var now = _clock.UtcNow;
        var ch = await _db.Challenges.AsNoTracking()
            .FirstOrDefaultAsync(c => c.EmployeeId == emp.Id && c.Nonce == req.Nonce);

        if (ch == null || ch.Used || ch.ExpiresAt < now)
            throw ApiException.BadRequest("The code is invalid or expired. Request a new one.");

        // burn the code atomically so it can never be replayed (even if verification below fails)
        var burned = await _db.Challenges
            .Where(c => c.Id == ch.Id && !c.Used)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Used, true));
        if (burned == 0)
            throw ApiException.BadRequest("The code is invalid or expired. Request a new one.");

        if (!Crypto.VerifySignature(emp.DevicePublicKey, req.Nonce, req.Signature))
            throw ApiException.Forbidden("Fingerprint verification failed.");

        var distance = Geo.DistanceMeters(req.Latitude, req.Longitude, settings.OfficeLat, settings.OfficeLng);
        if (distance > settings.RadiusM)
            throw ApiException.Forbidden(
                $"You are {Math.Round(distance)} m from the office. You must be within {settings.RadiusM} m.");

        return distance;
    }

    // ------------------------------------------------------------ history
    public async Task<List<AttendanceItem>> MyHistoryAsync(int employeeId, DateOnly? from, DateOnly? to)
    {
        var end = to ?? _clock.Today;
        var start = from ?? end.AddDays(-30);
        if (start > end) throw ApiException.BadRequest("'from' must be before 'to'.");
        if (end.DayNumber - start.DayNumber > 366) throw ApiException.BadRequest("Maximum range is one year.");

        var rows = await _db.Attendance.AsNoTracking()
            .Where(a => a.EmployeeId == employeeId && a.WorkDate >= start && a.WorkDate <= end)
            .OrderByDescending(a => a.WorkDate)
            .ToListAsync();

        return rows.Select(a => new AttendanceItem(
            a.Id, a.WorkDate,
            _clock.ToLocalOffset(a.CheckIn), _clock.ToLocalOffset(a.CheckOut),
            a.IsLate, a.IsEarlyLeave)).ToList();
    }

    // ------------------------------------------------------------ admin report
    public async Task<AdminAttendanceResponse> DailyReportAsync(DateOnly date, string? statusFilter)
    {
        var today = _clock.Today;
        var weekend = _clock.IsWeekend(date);

        var records = await _db.Attendance.AsNoTracking()
            .Where(a => a.WorkDate == date && a.CheckIn != null)
            .ToListAsync();
        var byEmployee = records.ToDictionary(r => r.EmployeeId);
        var recordOwnerIds = byEmployee.Keys.ToList();

        // active employees + anybody who has a record that day (e.g. someone deactivated later)
        var employees = await _db.Employees.AsNoTracking()
            .Where(e => (e.IsActive && e.Role == Roles.Employee) || recordOwnerIds.Contains(e.Id))
            .OrderBy(e => e.EmployeeNumber)
            .ToListAsync();

        var rows = new List<AdminAttendanceRow>();
        foreach (var e in employees)
        {
            if (byEmployee.TryGetValue(e.Id, out var r))
            {
                rows.Add(new AdminAttendanceRow(e.Id, e.EmployeeNumber, e.Name,
                    r.IsLate ? "Late" : "Present",
                    _clock.ToLocalOffset(r.CheckIn), _clock.ToLocalOffset(r.CheckOut),
                    r.IsLate, r.IsEarlyLeave));
            }
            else
            {
                var status = weekend ? "Weekend" : date > today ? "Upcoming" : "Absent";
                rows.Add(new AdminAttendanceRow(e.Id, e.EmployeeNumber, e.Name, status, null, null, false, false));
            }
        }

        var present = rows.Count(x => x.Status == "Present");
        var late = rows.Count(x => x.Status == "Late");
        var absent = rows.Count(x => x.Status == "Absent");

        if (!string.IsNullOrWhiteSpace(statusFilter))
            rows = rows.Where(x => x.Status.Equals(statusFilter.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();

        return new AdminAttendanceResponse(date, weekend, employees.Count, present, late, absent, rows);
    }
}
