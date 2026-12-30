using Chandanala.ERP.Domain.Operations.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Operations;

public sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.ToTable("employees", "operations");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.EmployeeCode).HasMaxLength(40).IsRequired();
        builder.Property(x => x.FullName).HasMaxLength(150).IsRequired();
        builder.Property(x => x.RoleTitle).HasMaxLength(80).IsRequired();
        builder.Property(x => x.Phone).HasMaxLength(20);
        builder.Property(x => x.DateOfJoining).IsRequired();
        builder.Property(x => x.MonthlyBaseSalary).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.IsActive)
            .HasDefaultValue(true)
            .HasSentinel(true)
            .IsRequired();

        builder.Property(x => x.RowVersion)
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();

        builder.HasIndex(x => x.EmployeeCode).IsUnique();
        builder.HasIndex(x => x.IsActive);
    }
}

public sealed class AttendanceRecordConfiguration : IEntityTypeConfiguration<AttendanceRecord>
{
    public void Configure(EntityTypeBuilder<AttendanceRecord> builder)
    {
        builder.ToTable("attendance_records", "operations");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.EmployeeId).IsRequired();
        builder.Property(x => x.AttendanceDate).IsRequired();
        builder.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(24)
            .HasDefaultValue(AttendanceStatus.Present)
            .HasSentinel((AttendanceStatus)(-1))
            .IsRequired();
        builder.Property(x => x.Notes).HasMaxLength(300);

        builder.Property(x => x.RowVersion)
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();

        builder.HasOne<Employee>()
            .WithMany()
            .HasForeignKey(x => x.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.EmployeeId, x.AttendanceDate }).IsUnique();
        builder.HasIndex(x => x.AttendanceDate);
    }
}

public sealed class SalaryRunConfiguration : IEntityTypeConfiguration<SalaryRun>
{
    public void Configure(EntityTypeBuilder<SalaryRun> builder)
    {
        builder.ToTable("salary_runs", "operations");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.RunNumber).HasMaxLength(50).IsRequired();
        builder.Property(x => x.PeriodYear).IsRequired();
        builder.Property(x => x.PeriodMonth).IsRequired();
        builder.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(24)
            .HasDefaultValue(SalaryRunStatus.Draft)
            .HasSentinel((SalaryRunStatus)(-1))
            .IsRequired();
        builder.Property(x => x.TotalGrossAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.TotalDeductions).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.TotalNetAmount).HasPrecision(18, 2).IsRequired();

        builder.Property(x => x.RowVersion)
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();

        builder.HasMany(x => x.Slips)
            .WithOne()
            .HasForeignKey(s => s.SalaryRunId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(x => x.Slips)
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(x => x.RunNumber).IsUnique();
        builder.HasIndex(x => new { x.PeriodYear, x.PeriodMonth, x.Status });
    }
}

public sealed class SalarySlipConfiguration : IEntityTypeConfiguration<SalarySlip>
{
    public void Configure(EntityTypeBuilder<SalarySlip> builder)
    {
        builder.ToTable("salary_slips", "operations");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.SalaryRunId).IsRequired();
        builder.Property(x => x.EmployeeId).IsRequired();
        builder.Property(x => x.BaseSalary).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.WorkingDays).HasPrecision(5, 2).IsRequired();
        builder.Property(x => x.PresentDays).HasPrecision(5, 2).IsRequired();
        builder.Property(x => x.Bonus).HasPrecision(18, 2).IsRequired();
        builder.Property(x => x.Deductions).HasPrecision(18, 2).IsRequired();
        builder.Ignore(x => x.GrossPay);
        builder.Ignore(x => x.NetPay);

        builder.HasOne<Employee>()
            .WithMany()
            .HasForeignKey(x => x.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.SalaryRunId, x.EmployeeId }).IsUnique();
        builder.HasIndex(x => x.EmployeeId);
    }
}
