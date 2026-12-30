using Chandanala.ERP.Domain.Operations.Entities;
using Chandanala.ERP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Chandanala.ERP.Infrastructure.Tests;

public sealed class EmployeeSalaryAndAttendanceTests
{
    private static readonly DateTime NowUtc = new(2026, 12, 30, 8, 30, 0, DateTimeKind.Utc);
    private static readonly DateOnly Today = new(2026, 12, 30);

    private static IModel BuildOperationsModel()
    {
        var options = new DbContextOptionsBuilder<OperationsDbContext>()
            .UseNpgsql("Host=localhost;Database=model_only;Username=postgres;Password=unused")
            .Options;

        using var db = new OperationsDbContext(options);
        return db.Model;
    }

    [Fact]
    public void EmployeeAndAttendance_RejectNegativeSalaryAndInvalidCheckOut()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Employee.Create("EMP-01", "Ramesh", "Pharmacist", Today, -100m));

        var emp = Employee.Create("EMP-01", "Ramesh", "Pharmacist", Today, 24000m);
        Assert.Throws<ArgumentOutOfRangeException>(() => emp.UpdateSalary(-1m));

        Assert.Throws<ArgumentException>(() =>
            AttendanceRecord.Create(emp.Id, Today, AttendanceStatus.Present, NowUtc, NowUtc.AddMinutes(-10)));

        var valid = AttendanceRecord.Create(emp.Id, Today, AttendanceStatus.Present, NowUtc, NowUtc.AddHours(8));
        Assert.Equal(AttendanceStatus.Present, valid.Status);
    }

    [Fact]
    public void SalaryCalculation_HandlesPayableDaysBonusAndDeductionsDeterministically()
    {
        var payableDays = SalarySlip.ComputePayableDays([
            AttendanceStatus.Present,
            AttendanceStatus.HalfDay,
            AttendanceStatus.PaidLeave,
            AttendanceStatus.UnpaidLeave,
            AttendanceStatus.Absent
        ]);
        Assert.Equal(2.5m, payableDays);

        var run = SalaryRun.Create("SAL-2026-12", 2026, 12);
        var empId = Guid.NewGuid();
        var slip = run.AddSlip(empId, baseSalary: 30000m, workingDays: 30m, presentDays: 25.5m, bonus: 1500m, deductions: 500m);

        Assert.Equal(27000m, slip.GrossPay);
        Assert.Equal(26500m, slip.NetPay);
        Assert.Equal(27000m, run.TotalGrossAmount);
        Assert.Equal(500m, run.TotalDeductions);
        Assert.Equal(26500m, run.TotalNetAmount);
        Assert.Throws<InvalidOperationException>(() => run.AddSlip(empId, 30000m, 30m, 30m));
    }

    [Fact]
    public void SalaryRun_EnforcesDraftApprovedPaidAndDraftCancelledTransitions()
    {
        var run = SalaryRun.Create("SAL-2026-12-A", 2026, 12);
        Assert.Throws<InvalidOperationException>(() => run.Approve(NowUtc));

        run.AddSlip(Guid.NewGuid(), 20000m, 30m, 30m);
        run.Approve(NowUtc);
        Assert.Equal(SalaryRunStatus.Approved, run.Status);
        Assert.Throws<InvalidOperationException>(() => run.Cancel(NowUtc.AddMinutes(5)));

        run.MarkPaid(NowUtc.AddHours(1));
        Assert.Equal(SalaryRunStatus.Paid, run.Status);
        Assert.Throws<InvalidOperationException>(() => run.Approve(NowUtc.AddHours(2)));

        var cancelled = SalaryRun.Create("SAL-2026-12-B", 2026, 12);
        cancelled.Cancel(NowUtc);
        Assert.Equal(SalaryRunStatus.Cancelled, cancelled.Status);
        Assert.Throws<InvalidOperationException>(() => cancelled.MarkPaid(NowUtc.AddMinutes(5)));
    }

    [Fact]
    public void OperationsDbContext_MapsHrTablesUniqueIndexesForeignKeysAndSentinels()
    {
        var model = BuildOperationsModel();
        var employee = model.FindEntityType(typeof(Employee))!;
        var attendance = model.FindEntityType(typeof(AttendanceRecord))!;
        var run = model.FindEntityType(typeof(SalaryRun))!;
        var slip = model.FindEntityType(typeof(SalarySlip))!;

        Assert.Equal("employees", employee.GetTableName());
        Assert.Equal("attendance_records", attendance.GetTableName());
        Assert.Equal("salary_runs", run.GetTableName());
        Assert.Equal("salary_slips", slip.GetTableName());

        Assert.Equal(true, employee.FindProperty(nameof(Employee.IsActive))!.Sentinel);
        Assert.Equal((AttendanceStatus)(-1), attendance.FindProperty(nameof(AttendanceRecord.Status))!.Sentinel);
        Assert.Equal((SalaryRunStatus)(-1), run.FindProperty(nameof(SalaryRun.Status))!.Sentinel);

        Assert.Equal("xmin", employee.FindProperty(nameof(Employee.RowVersion))!.GetColumnName());
        Assert.Equal("xmin", attendance.FindProperty(nameof(AttendanceRecord.RowVersion))!.GetColumnName());
        Assert.Equal("xmin", run.FindProperty(nameof(SalaryRun.RowVersion))!.GetColumnName());

        Assert.Contains(employee.GetIndexes(), i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual([nameof(Employee.EmployeeCode)]));
        Assert.Contains(attendance.GetIndexes(), i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual([nameof(AttendanceRecord.EmployeeId), nameof(AttendanceRecord.AttendanceDate)]));
        Assert.Contains(run.GetIndexes(), i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual([nameof(SalaryRun.RunNumber)]));
        Assert.Contains(slip.GetIndexes(), i => i.IsUnique && i.Properties.Select(p => p.Name).SequenceEqual([nameof(SalarySlip.SalaryRunId), nameof(SalarySlip.EmployeeId)]));

        Assert.Contains(attendance.GetForeignKeys(), fk => fk.DeleteBehavior == DeleteBehavior.Restrict && fk.Properties[0].Name == nameof(AttendanceRecord.EmployeeId));
        Assert.Contains(slip.GetForeignKeys(), fk => fk.DeleteBehavior == DeleteBehavior.Restrict && fk.Properties[0].Name == nameof(SalarySlip.SalaryRunId));
        Assert.Contains(slip.GetForeignKeys(), fk => fk.DeleteBehavior == DeleteBehavior.Restrict && fk.Properties[0].Name == nameof(SalarySlip.EmployeeId));
        Assert.Null(slip.FindProperty(nameof(SalarySlip.NetPay)));
    }
}
