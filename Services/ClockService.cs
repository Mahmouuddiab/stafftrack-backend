namespace AttendanceApi.Services;

/// <summary>
/// All "office time" logic lives here. Times are stored in UTC; work dates and the
/// late / early-leave rules use the office time zone (App:TimeZone, default Asia/Riyadh).
/// </summary>
public class ClockService
{
    private readonly TimeZoneInfo _tz;
    private readonly HashSet<DayOfWeek> _weekend;

    public ClockService(IConfiguration cfg)
    {
        _tz = ResolveTimeZone(cfg["App:TimeZone"] ?? "Asia/Riyadh");

        var days = cfg.GetSection("App:WeekendDays").Get<string[]>() ?? new[] { "Friday" };
        _weekend = days
            .Select(d => Enum.TryParse<DayOfWeek>(d, true, out var v) ? (DayOfWeek?)v : null)
            .Where(d => d.HasValue)
            .Select(d => d!.Value)
            .ToHashSet();
    }

    private static TimeZoneInfo ResolveTimeZone(string id)
    {
        // Linux uses IANA ids, Windows hosting may use "Arab Standard Time". Try both, then fall back to UTC+3.
        foreach (var candidate in new[] { id, "Asia/Riyadh", "Arab Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(candidate); }
            catch (Exception) { /* try next */ }
        }
        return TimeZoneInfo.CreateCustomTimeZone("UTC+3", TimeSpan.FromHours(3), "UTC+3", "UTC+3");
    }

    public DateTime UtcNow => DateTime.UtcNow;

    public DateTime ToLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _tz);

    public DateTimeOffset ToLocalOffset(DateTime utc)
    {
        var u = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        var local = DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(u, _tz), DateTimeKind.Unspecified);
        return new DateTimeOffset(local, _tz.GetUtcOffset(u));
    }

    public DateTimeOffset? ToLocalOffset(DateTime? utc) => utc.HasValue ? ToLocalOffset(utc.Value) : null;

    public DateOnly Today => DateOnly.FromDateTime(ToLocal(UtcNow));

    public bool IsWeekend(DateOnly d) => _weekend.Contains(d.DayOfWeek);
}
