using Chandanala.ERP.Domain.Common.Base;
using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Domain.Finance.Entities;

public sealed class RecurringExpenseSchedule : AuditableEntity
{
    private RecurringExpenseSchedule()
    {
    }

    public string Title { get; private set; } = string.Empty;

    public Guid ExpenseAccountId { get; private set; }

    public RecurrenceFrequency Frequency { get; private set; }

    public decimal ExpectedAmount { get; private set; }

    public DateOnly NextDueDate { get; private set; }

    public DateOnly? LastPaidDate { get; private set; }

    public bool IsActive { get; private set; } = true;

    public string? Remarks { get; private set; }

    public static RecurringExpenseSchedule Create(
        string title,
        Guid expenseAccountId,
        RecurrenceFrequency frequency,
        decimal expectedAmount,
        DateOnly nextDueDate,
        string? remarks = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Title is required.", nameof(title));

        if (expenseAccountId == Guid.Empty)
            throw new ArgumentException("ExpenseAccountId is required.", nameof(expenseAccountId));

        if (expectedAmount <= 0m)
            throw new ArgumentOutOfRangeException(nameof(expectedAmount), "ExpectedAmount must be greater than zero.");

        return new RecurringExpenseSchedule
        {
            Title = title.Trim(),
            ExpenseAccountId = expenseAccountId,
            Frequency = frequency,
            ExpectedAmount = expectedAmount,
            NextDueDate = nextDueDate,
            IsActive = true,
            Remarks = string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim()
        };
    }

    public ExpenseEntry CreatePendingDraft(string expenseNumber, DateOnly expenseDate, string enteredBy)
    {
        return ExpenseEntry.Create(
            expenseNumber: expenseNumber,
            expenseDate: expenseDate,
            expenseAccountId: ExpenseAccountId,
            description: Title,
            paidTo: Title,
            paymentMode: ExpensePaymentMode.Unpaid,
            amountPaid: 0m,
            gstTreatment: GstTreatment.NoGst,
            gstRatePercent: 0m,
            taxableAmount: ExpectedAmount,
            cgstAmount: 0m,
            sgstAmount: 0m,
            igstAmount: 0m,
            totalAmount: ExpectedAmount,
            enteredBy: enteredBy,
            recurringScheduleId: Id,
            remarks: Remarks);
    }
}
