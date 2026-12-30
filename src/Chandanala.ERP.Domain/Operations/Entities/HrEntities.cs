using Chandanala.ERP.Domain.Common.Base;

namespace Chandanala.ERP.Domain.Operations.Entities;

public enum AttendanceStatus
{
    Present = 1,
    Absent = 2,
    HalfDay = 3,
    PaidLeave = 4,
    UnpaidLeave = 5
}

public enum SalaryRunStatus
{
    Draft = 1,
    Approved = 2,
    Paid = 3,
    Cancelled = 4
}

public sealed class Employee : AuditableEntity
{
    private Employee()
    {
    }

    public string EmployeeCode { get; private set; } = string.Empty;

    public string FullName { get; private set; } = string.Empty;

    public string RoleTitle { get; private set; } = string.Empty;

    public Guid? LinkedUserId { get; private set; }

    public string? Phone { get; private set; }

    public DateOnly DateOfJoining { get; private set; }

    public decimal MonthlyBaseSalary { get; private set; }

    public bool IsActive { get; private set; } = true;

    // Mapped to PostgreSQL system column xmin in EF configuration
    public uint RowVersion { get; private set; }

    public static Employee Create(
        string employeeCode,
        string fullName,
        string roleTitle,
        DateOnly dateOfJoining,
        decimal monthlyBaseSalary,
        string? phone = null,
        Guid? linkedUserId = null,
        Guid? id = null)
    {
        if (string.IsNullOrWhiteSpace(employeeCode))
            throw new ArgumentException("EmployeeCode is required.", nameof(employeeCode));

        if (string.IsNullOrWhiteSpace(fullName))
            throw new ArgumentException("FullName is required.", nameof(fullName));

        if (string.IsNullOrWhiteSpace(roleTitle))
            throw new ArgumentException("RoleTitle is required.", nameof(roleTitle));

        if (monthlyBaseSalary < 0m)
            throw new ArgumentOutOfRangeException(nameof(monthlyBaseSalary), monthlyBaseSalary, "MonthlyBaseSalary cannot be negative.");

        if (linkedUserId == Guid.Empty)
            throw new ArgumentException("LinkedUserId cannot be Guid.Empty.", nameof(linkedUserId));

        return new Employee
        {
            Id = id is { } explicitId && explicitId != Guid.Empty ? explicitId : Guid.NewGuid(),
            EmployeeCode = employeeCode.Trim().ToUpperInvariant(),
            FullName = fullName.Trim(),
            RoleTitle = roleTitle.Trim(),
            DateOfJoining = dateOfJoining,
            MonthlyBaseSalary = decimal.Round(monthlyBaseSalary, 2, MidpointRounding.AwayFromZero),
            Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim(),
            LinkedUserId = linkedUserId,
            IsActive = true
        };
    }

    public void UpdateSalary(decimal monthlyBaseSalary)
    {
        if (monthlyBaseSalary < 0m)
            throw new ArgumentOutOfRangeException(nameof(monthlyBaseSalary), monthlyBaseSalary, "MonthlyBaseSalary cannot be negative.");

        MonthlyBaseSalary = decimal.Round(monthlyBaseSalary, 2, MidpointRounding.AwayFromZero);
    }

    public void UpdateDetails(string fullName, string roleTitle, string? phone)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            throw new ArgumentException("FullName is required.", nameof(fullName));

        if (string.IsNullOrWhiteSpace(roleTitle))
            throw new ArgumentException("RoleTitle is required.", nameof(roleTitle));

        FullName = fullName.Trim();
        RoleTitle = roleTitle.Trim();
        Phone = string.IsNullOrWhiteSpace(phone) ? null : phone.Trim();
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}

public sealed class AttendanceRecord : AuditableEntity
{
    private AttendanceRecord()
    {
    }

    public Guid EmployeeId { get; private set; }

    public DateOnly AttendanceDate { get; private set; }

    public AttendanceStatus Status { get; private set; } = AttendanceStatus.Present;

    public DateTime? CheckInUtc { get; private set; }

    public DateTime? CheckOutUtc { get; private set; }

    public string? Notes { get; private set; }

    // Mapped to PostgreSQL system column xmin in EF configuration
    public uint RowVersion { get; private set; }

    public static AttendanceRecord Create(
        Guid employeeId,
        DateOnly attendanceDate,
        AttendanceStatus status,
        DateTime? checkInUtc = null,
        DateTime? checkOutUtc = null,
        string? notes = null,
        Guid? id = null)
    {
        if (employeeId == Guid.Empty)
            throw new ArgumentException("EmployeeId is required.", nameof(employeeId));

        if (!Enum.IsDefined(status))
            throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported attendance status.");

        var normalizedIn = checkInUtc.HasValue ? DateTime.SpecifyKind(checkInUtc.Value, DateTimeKind.Utc) : (DateTime?)null;
        var normalizedOut = checkOutUtc.HasValue ? DateTime.SpecifyKind(checkOutUtc.Value, DateTimeKind.Utc) : (DateTime?)null;

        if (normalizedIn.HasValue && normalizedOut.HasValue && normalizedOut.Value < normalizedIn.Value)
            throw new ArgumentException("CheckOutUtc cannot be earlier than CheckInUtc.", nameof(checkOutUtc));

        return new AttendanceRecord
        {
            Id = id is { } explicitId && explicitId != Guid.Empty ? explicitId : Guid.NewGuid(),
            EmployeeId = employeeId,
            AttendanceDate = attendanceDate,
            Status = status,
            CheckInUtc = normalizedIn,
            CheckOutUtc = normalizedOut,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
        };
    }

    public void Update(AttendanceStatus status, DateTime? checkInUtc, DateTime? checkOutUtc, string? notes)
    {
        if (!Enum.IsDefined(status))
            throw new ArgumentOutOfRangeException(nameof(status), status, "Unsupported attendance status.");

        var normalizedIn = checkInUtc.HasValue ? DateTime.SpecifyKind(checkInUtc.Value, DateTimeKind.Utc) : (DateTime?)null;
        var normalizedOut = checkOutUtc.HasValue ? DateTime.SpecifyKind(checkOutUtc.Value, DateTimeKind.Utc) : (DateTime?)null;

        if (normalizedIn.HasValue && normalizedOut.HasValue && normalizedOut.Value < normalizedIn.Value)
            throw new ArgumentException("CheckOutUtc cannot be earlier than CheckInUtc.", nameof(checkOutUtc));

        Status = status;
        CheckInUtc = normalizedIn;
        CheckOutUtc = normalizedOut;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
    }
}

public sealed class SalaryRun : AuditableEntity
{
    private readonly List<SalarySlip> _slips = [];

    private SalaryRun()
    {
    }

    public string RunNumber { get; private set; } = string.Empty;

    public int PeriodYear { get; private set; }

    public int PeriodMonth { get; private set; }

    public SalaryRunStatus Status { get; private set; } = SalaryRunStatus.Draft;

    public decimal TotalGrossAmount { get; private set; }

    public decimal TotalDeductions { get; private set; }

    public decimal TotalNetAmount { get; private set; }

    public DateTime? ApprovedAtUtc { get; private set; }

    public DateTime? PaidAtUtc { get; private set; }

    public DateTime? CancelledAtUtc { get; private set; }

    public IReadOnlyCollection<SalarySlip> Slips => _slips.AsReadOnly();

    // Mapped to PostgreSQL system column xmin in EF configuration
    public uint RowVersion { get; private set; }

    public static SalaryRun Create(string runNumber, int periodYear, int periodMonth, Guid? id = null)
    {
        if (string.IsNullOrWhiteSpace(runNumber))
            throw new ArgumentException("RunNumber is required.", nameof(runNumber));

        if (periodYear is < 2000 or > 2100)
            throw new ArgumentOutOfRangeException(nameof(periodYear), periodYear, "PeriodYear must be between 2000 and 2100.");

        if (periodMonth is < 1 or > 12)
            throw new ArgumentOutOfRangeException(nameof(periodMonth), periodMonth, "PeriodMonth must be between 1 and 12.");

        return new SalaryRun
        {
            Id = id is { } explicitId && explicitId != Guid.Empty ? explicitId : Guid.NewGuid(),
            RunNumber = runNumber.Trim().ToUpperInvariant(),
            PeriodYear = periodYear,
            PeriodMonth = periodMonth,
            Status = SalaryRunStatus.Draft
        };
    }

    public SalarySlip AddSlip(
        Guid employeeId,
        decimal baseSalary,
        decimal workingDays,
        decimal presentDays,
        decimal bonus = 0m,
        decimal deductions = 0m)
    {
        if (Status != SalaryRunStatus.Draft)
            throw new InvalidOperationException($"Cannot modify slips on salary run in status '{Status}'.");

        if (_slips.Any(s => s.EmployeeId == employeeId))
            throw new InvalidOperationException($"Employee '{employeeId}' already has a slip in salary run '{RunNumber}'.");

        var slip = SalarySlip.Create(Id, employeeId, baseSalary, workingDays, presentDays, bonus, deductions);
        _slips.Add(slip);
        RecalculateTotals();
        return slip;
    }

    public void Approve(DateTime utcNow)
    {
        if (Status != SalaryRunStatus.Draft)
            throw new InvalidOperationException($"Cannot approve salary run in status '{Status}'.");

        if (_slips.Count == 0)
            throw new InvalidOperationException("Cannot approve a salary run with no slips.");

        RecalculateTotals();
        ApprovedAtUtc = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        Status = SalaryRunStatus.Approved;
    }

    public void MarkPaid(DateTime utcNow)
    {
        if (Status != SalaryRunStatus.Approved)
            throw new InvalidOperationException($"Cannot mark salary run paid in status '{Status}'.");

        PaidAtUtc = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        Status = SalaryRunStatus.Paid;
    }

    public void Cancel(DateTime utcNow)
    {
        if (Status != SalaryRunStatus.Draft)
            throw new InvalidOperationException($"Cannot cancel salary run in status '{Status}'.");

        CancelledAtUtc = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        Status = SalaryRunStatus.Cancelled;
    }

    public void RecalculateTotals()
    {
        TotalGrossAmount = _slips.Sum(s => s.GrossPay);
        TotalDeductions = _slips.Sum(s => s.Deductions);
        TotalNetAmount = _slips.Sum(s => s.NetPay);
    }
}

public sealed class SalarySlip : AuditableEntity
{
    private SalarySlip()
    {
    }

    public Guid SalaryRunId { get; private set; }

    public Guid EmployeeId { get; private set; }

    public decimal BaseSalary { get; private set; }

    public decimal WorkingDays { get; private set; }

    public decimal PresentDays { get; private set; }

    public decimal Bonus { get; private set; }

    public decimal Deductions { get; private set; }

    public decimal GrossPay => WorkingDays <= 0m
        ? 0m
        : decimal.Round((BaseSalary * (Math.Min(PresentDays, WorkingDays) / WorkingDays)) + Bonus, 2, MidpointRounding.AwayFromZero);

    public decimal NetPay => Math.Max(0m, decimal.Round(GrossPay - Deductions, 2, MidpointRounding.AwayFromZero));

    public static decimal ComputePayableDays(IEnumerable<AttendanceStatus> statuses)
    {
        ArgumentNullException.ThrowIfNull(statuses);

        decimal days = 0m;
        foreach (var status in statuses)
        {
            days += status switch
            {
                AttendanceStatus.Present => 1m,
                AttendanceStatus.PaidLeave => 1m,
                AttendanceStatus.HalfDay => 0.5m,
                _ => 0m
            };
        }
        return days;
    }

    internal static SalarySlip Create(
        Guid salaryRunId,
        Guid employeeId,
        decimal baseSalary,
        decimal workingDays,
        decimal presentDays,
        decimal bonus,
        decimal deductions)
    {
        if (salaryRunId == Guid.Empty)
            throw new ArgumentException("SalaryRunId is required.", nameof(salaryRunId));

        if (employeeId == Guid.Empty)
            throw new ArgumentException("EmployeeId is required.", nameof(employeeId));

        if (baseSalary < 0m)
            throw new ArgumentOutOfRangeException(nameof(baseSalary), baseSalary, "BaseSalary cannot be negative.");

        if (workingDays <= 0m)
            throw new ArgumentOutOfRangeException(nameof(workingDays), workingDays, "WorkingDays must be greater than zero.");

        if (presentDays < 0m)
            throw new ArgumentOutOfRangeException(nameof(presentDays), presentDays, "PresentDays cannot be negative.");

        if (bonus < 0m)
            throw new ArgumentOutOfRangeException(nameof(bonus), bonus, "Bonus cannot be negative.");

        if (deductions < 0m)
            throw new ArgumentOutOfRangeException(nameof(deductions), deductions, "Deductions cannot be negative.");

        return new SalarySlip
        {
            Id = Guid.NewGuid(),
            SalaryRunId = salaryRunId,
            EmployeeId = employeeId,
            BaseSalary = decimal.Round(baseSalary, 2, MidpointRounding.AwayFromZero),
            WorkingDays = workingDays,
            PresentDays = presentDays,
            Bonus = decimal.Round(bonus, 2, MidpointRounding.AwayFromZero),
            Deductions = decimal.Round(deductions, 2, MidpointRounding.AwayFromZero)
        };
    }
}
