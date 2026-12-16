using AttendanceApi.Models;
using Microsoft.EntityFrameworkCore;

namespace AttendanceApi.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<AttendanceRecord> Attendance => Set<AttendanceRecord>();
    public DbSet<Challenge> Challenges => Set<Challenge>();
    public DbSet<Setting> Settings => Set<Setting>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Employee>(e =>
        {
            e.ToTable("employees");
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.EmployeeNumber).HasColumnName("employee_number").HasMaxLength(50).IsRequired();
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
            e.Property(x => x.PasswordHash).HasColumnName("password_hash").HasMaxLength(100).IsRequired();
            e.Property(x => x.Role).HasColumnName("role").HasMaxLength(20).IsRequired();
            e.Property(x => x.DevicePublicKey).HasColumnName("device_public_key").HasMaxLength(500);
            e.Property(x => x.IsActive).HasColumnName("is_active");
            e.Property(x => x.MustChangePassword).HasColumnName("must_change_password");
            e.HasIndex(x => x.EmployeeNumber).IsUnique();
        });

        b.Entity<AttendanceRecord>(e =>
        {
            e.ToTable("attendance");
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.EmployeeId).HasColumnName("employee_id");
            e.Property(x => x.WorkDate).HasColumnName("work_date");
            e.Property(x => x.CheckIn).HasColumnName("check_in");
            e.Property(x => x.CheckOut).HasColumnName("check_out");
            e.Property(x => x.IsLate).HasColumnName("is_late");
            e.Property(x => x.IsEarlyLeave).HasColumnName("is_early_leave");
            e.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Cascade);
            // one row per employee per day
            e.HasIndex(x => new { x.EmployeeId, x.WorkDate }).IsUnique();
            e.HasIndex(x => x.WorkDate);
        });

        b.Entity<Challenge>(e =>
        {
            e.ToTable("challenges");
            e.Property(x => x.Id).HasColumnName("id");
            e.Property(x => x.EmployeeId).HasColumnName("employee_id");
            e.Property(x => x.Nonce).HasColumnName("nonce").HasMaxLength(100).IsRequired();
            e.Property(x => x.ExpiresAt).HasColumnName("expires_at");
            e.Property(x => x.Used).HasColumnName("used");
            e.HasIndex(x => new { x.EmployeeId, x.Nonce });
        });

        b.Entity<Setting>(e =>
        {
            e.ToTable("settings");
            e.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            e.Property(x => x.WorkStart).HasColumnName("work_start");
            e.Property(x => x.WorkEnd).HasColumnName("work_end");
            e.Property(x => x.GraceMinutes).HasColumnName("grace_minutes");
            e.Property(x => x.OfficeLat).HasColumnName("office_lat");
            e.Property(x => x.OfficeLng).HasColumnName("office_lng");
            e.Property(x => x.RadiusM).HasColumnName("radius_m");
        });
    }
}
