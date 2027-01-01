namespace Chandanala.ERP.Application.Operations.Sales;

public static class WholesaleCreditBlockReasons
{
    public const string CreditLimitExceeded = "CREDIT_LIMIT_EXCEEDED";
    public const string CreditHold = "CREDIT_HOLD";
    public const string OverdueInvoice = "OVERDUE_INVOICE";
    public const string DrugLicenseMissingOrExpired = "DRUG_LICENSE_MISSING_OR_EXPIRED";
    public const string InvalidCreditTerms = "INVALID_CREDIT_TERMS";
}

public sealed record WholesaleCreditEvaluationInput(
    string PaymentMode,
    decimal OrderTotal,
    DateOnly AsOfDate,
    decimal? CreditLimit = null,
    decimal? CurrentOutstanding = null,
    bool IsCreditHold = false,
    int? CreditDays = null,
    DateOnly? OldestUnpaidInvoiceDueDate = null,
    string? DrugLicenseNumber = null,
    DateOnly? DrugLicenseExpiryDate = null,
    bool RequireDrugLicense = false);

public sealed record WholesaleCreditEvaluationResult(
    bool IsCreditSale,
    decimal OrderTotal,
    decimal CurrentOutstanding,
    decimal ProjectedOutstanding,
    decimal? CreditLimit,
    decimal? AvailableCredit,
    bool IsBlocked,
    IReadOnlyList<string> BlockingReasons);

public interface IWholesaleCreditEvaluator
{
    WholesaleCreditEvaluationResult Evaluate(WholesaleCreditEvaluationInput input);
}

public sealed class WholesaleCreditEvaluator : IWholesaleCreditEvaluator
{
    public WholesaleCreditEvaluationResult Evaluate(WholesaleCreditEvaluationInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var reasons = new List<string>();
        var isCreditSale = string.Equals(input.PaymentMode?.Trim(), "Credit", StringComparison.OrdinalIgnoreCase);

        var orderTotal = RoundMoney(input.OrderTotal);
        var currentOutstanding = RoundMoney(input.CurrentOutstanding ?? 0m);
        decimal? creditLimit = input.CreditLimit.HasValue ? RoundMoney(input.CreditLimit.Value) : null;

        if (orderTotal < 0m || currentOutstanding < 0m || creditLimit is < 0m || input.CreditDays is < 0)
        {
            reasons.Add(WholesaleCreditBlockReasons.InvalidCreditTerms);
        }

        if (input.RequireDrugLicense &&
            (string.IsNullOrWhiteSpace(input.DrugLicenseNumber) ||
             input.DrugLicenseExpiryDate is null ||
             input.DrugLicenseExpiryDate.Value < input.AsOfDate))
        {
            reasons.Add(WholesaleCreditBlockReasons.DrugLicenseMissingOrExpired);
        }

        var projectedOutstanding = isCreditSale
            ? RoundMoney(currentOutstanding + orderTotal)
            : currentOutstanding;

        decimal? availableCredit = creditLimit is > 0m
            ? RoundMoney(creditLimit.Value - currentOutstanding)
            : null;

        if (isCreditSale)
        {
            if (input.IsCreditHold)
            {
                reasons.Add(WholesaleCreditBlockReasons.CreditHold);
            }

            if (input.OldestUnpaidInvoiceDueDate is not null &&
                input.OldestUnpaidInvoiceDueDate.Value < input.AsOfDate)
            {
                reasons.Add(WholesaleCreditBlockReasons.OverdueInvoice);
            }

            if (creditLimit is > 0m && projectedOutstanding > creditLimit.Value)
            {
                reasons.Add(WholesaleCreditBlockReasons.CreditLimitExceeded);
            }
        }

        return new WholesaleCreditEvaluationResult(
            IsCreditSale: isCreditSale,
            OrderTotal: orderTotal,
            CurrentOutstanding: currentOutstanding,
            ProjectedOutstanding: projectedOutstanding,
            CreditLimit: creditLimit,
            AvailableCredit: availableCredit,
            IsBlocked: reasons.Count > 0,
            BlockingReasons: reasons);
    }

    private static decimal RoundMoney(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
