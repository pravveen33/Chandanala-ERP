using System.Security.Cryptography;
using System.Text;
using Chandanala.ERP.Application.Abstractions.Persistence;
using Chandanala.ERP.Domain.Finance.Entities;
using Chandanala.ERP.Domain.Finance.Enums;
using Microsoft.EntityFrameworkCore;

namespace Chandanala.ERP.Infrastructure.Persistence.Seed;

public static class FinanceChartOfAccountsSeeder
{
    private static readonly (string Code, string Name, AccountType Type, NormalBalance Balance)[] BaselineDefinitions =
    [
        // Assets
        ("1010", "Cash in Hand", AccountType.Asset, NormalBalance.Debit),
        ("1020", "Primary Bank Account", AccountType.Asset, NormalBalance.Debit),
        ("1100", "Closing Stock (Medicine Inventory)", AccountType.Asset, NormalBalance.Debit),
        ("1200", "Accounts Receivable (Sundry Debtors)", AccountType.Asset, NormalBalance.Debit),
        ("1250", "Staff Advance", AccountType.Asset, NormalBalance.Debit),
        ("1301", "Input CGST", AccountType.Asset, NormalBalance.Debit),
        ("1302", "Input SGST", AccountType.Asset, NormalBalance.Debit),
        ("1303", "Input IGST", AccountType.Asset, NormalBalance.Debit),
        ("1410", "Chit Fund Receivable", AccountType.Asset, NormalBalance.Debit),
        ("1420", "Sagam / Sangam Receivable", AccountType.Asset, NormalBalance.Debit),
        ("1510", "Computers & Printers", AccountType.Asset, NormalBalance.Debit),
        ("1520", "Medicine Refrigerators & AC", AccountType.Asset, NormalBalance.Debit),
        ("1530", "Furniture & Fixtures", AccountType.Asset, NormalBalance.Debit),

        // Liabilities
        ("2100", "Accounts Payable (Sundry Creditors)", AccountType.Liability, NormalBalance.Credit),
        ("2110", "Expenses Payable", AccountType.Liability, NormalBalance.Credit),
        ("2120", "Credit Card Payable", AccountType.Liability, NormalBalance.Credit),
        ("2150", "Salary Payable", AccountType.Liability, NormalBalance.Credit),
        ("2201", "Output CGST", AccountType.Liability, NormalBalance.Credit),
        ("2202", "Output SGST", AccountType.Liability, NormalBalance.Credit),
        ("2203", "Output IGST", AccountType.Liability, NormalBalance.Credit),
        ("2310", "Chit Liability", AccountType.Liability, NormalBalance.Credit),

        // Equity
        ("3010", "Capital Account", AccountType.Equity, NormalBalance.Credit),
        ("3100", "Proprietor's Drawings", AccountType.Equity, NormalBalance.Credit),

        // Revenue
        ("4010", "Retail Sales", AccountType.Revenue, NormalBalance.Credit),
        ("4020", "Wholesale Sales", AccountType.Revenue, NormalBalance.Credit),
        ("4090", "Sales Returns", AccountType.Revenue, NormalBalance.Debit),
        ("4210", "Interest / Dividend Income", AccountType.Revenue, NormalBalance.Credit),

        // Cost of Goods
        ("5010", "Medicine Purchases", AccountType.Expense, NormalBalance.Debit),
        ("5090", "Purchase Returns", AccountType.Expense, NormalBalance.Credit),

        // Operating Expenses
        ("6010", "Shop Rent", AccountType.Expense, NormalBalance.Debit),
        ("6015", "House Rent", AccountType.Expense, NormalBalance.Debit),
        ("6020", "Employee Salaries", AccountType.Expense, NormalBalance.Debit),
        ("6030", "Electricity", AccountType.Expense, NormalBalance.Debit),
        ("6031", "Electricity - House", AccountType.Expense, NormalBalance.Debit),
        ("6035", "Water Charges", AccountType.Expense, NormalBalance.Debit),
        ("6040", "Internet", AccountType.Expense, NormalBalance.Debit),
        ("6041", "Shop Internet", AccountType.Expense, NormalBalance.Debit),
        ("6042", "House Internet", AccountType.Expense, NormalBalance.Debit),
        ("6050", "Telephone", AccountType.Expense, NormalBalance.Debit),
        ("6051", "Mobile Recharge", AccountType.Expense, NormalBalance.Debit),
        ("6060", "Software Subscription", AccountType.Expense, NormalBalance.Debit),
        ("6070", "Insurance", AccountType.Expense, NormalBalance.Debit),
        ("6080", "Security", AccountType.Expense, NormalBalance.Debit),
        ("6090", "Maintenance Contract", AccountType.Expense, NormalBalance.Debit),
        ("6110", "Tea & Refreshments", AccountType.Expense, NormalBalance.Debit),
        ("6120", "Cleaning", AccountType.Expense, NormalBalance.Debit),
        ("6130", "Stationery", AccountType.Expense, NormalBalance.Debit),
        ("6140", "Transportation", AccountType.Expense, NormalBalance.Debit),
        ("6145", "Bike Repair & Maintenance", AccountType.Expense, NormalBalance.Debit),
        ("6146", "Car Expenses & Maintenance", AccountType.Expense, NormalBalance.Debit),
        ("6150", "Fuel", AccountType.Expense, NormalBalance.Debit),
        ("6160", "Loading & Unloading", AccountType.Expense, NormalBalance.Debit),
        ("6170", "Courier", AccountType.Expense, NormalBalance.Debit),
        ("6180", "Delivery Expenses", AccountType.Expense, NormalBalance.Debit),
        ("6190", "Packaging", AccountType.Expense, NormalBalance.Debit),
        ("6210", "Computer Maintenance", AccountType.Expense, NormalBalance.Debit),
        ("6220", "Printer Maintenance", AccountType.Expense, NormalBalance.Debit),
        ("6230", "AC Maintenance", AccountType.Expense, NormalBalance.Debit),
        ("6240", "Refrigerator Maintenance", AccountType.Expense, NormalBalance.Debit),
        ("6250", "Electrical Repairs", AccountType.Expense, NormalBalance.Debit),
        ("6260", "Plumbing", AccountType.Expense, NormalBalance.Debit),
        ("6270", "Furniture Repairs", AccountType.Expense, NormalBalance.Debit),
        ("6280", "Building Maintenance", AccountType.Expense, NormalBalance.Debit),
        ("6310", "Professional Fees", AccountType.Expense, NormalBalance.Debit),
        ("6320", "Legal Expenses", AccountType.Expense, NormalBalance.Debit),
        ("6330", "Bank Charges", AccountType.Expense, NormalBalance.Debit),
        ("6340", "Audit Fees", AccountType.Expense, NormalBalance.Debit),
        ("6345", "GST Filing / Compliance Fees", AccountType.Expense, NormalBalance.Debit),
        ("6350", "Registration Fees", AccountType.Expense, NormalBalance.Debit),
        ("6360", "Licence Renewal", AccountType.Expense, NormalBalance.Debit),
        ("6361", "Labour Licence Fee", AccountType.Expense, NormalBalance.Debit),
        ("6362", "Pharmacist Licence Fee", AccountType.Expense, NormalBalance.Debit),
        ("6363", "Trade Licence Fee", AccountType.Expense, NormalBalance.Debit),
        ("6364", "Drug Licence / Inspection Fees", AccountType.Expense, NormalBalance.Debit),
        ("6370", "Office Expenses", AccountType.Expense, NormalBalance.Debit),
        ("6380", "Printing", AccountType.Expense, NormalBalance.Debit),
        ("6390", "Property Tax & Municipal Rates", AccountType.Expense, NormalBalance.Debit),
        ("6395", "Corporations & Municipal Fees", AccountType.Expense, NormalBalance.Debit),
        ("6410", "Staff Salary", AccountType.Expense, NormalBalance.Debit),
        ("6420", "Staff Bonus", AccountType.Expense, NormalBalance.Debit),
        ("6430", "Overtime", AccountType.Expense, NormalBalance.Debit),
        ("6440", "Staff Allowance", AccountType.Expense, NormalBalance.Debit),
        ("6450", "Staff Reimbursement", AccountType.Expense, NormalBalance.Debit),
        ("6460", "Training", AccountType.Expense, NormalBalance.Debit),
        ("6510", "Unexpected Expenses", AccountType.Expense, NormalBalance.Debit),
        ("6520", "Emergency Repairs", AccountType.Expense, NormalBalance.Debit),
        ("6530", "Festival Expenses", AccountType.Expense, NormalBalance.Debit),
        ("6540", "Business Travel", AccountType.Expense, NormalBalance.Debit),
        ("6550", "Donations", AccountType.Expense, NormalBalance.Debit),
        ("6560", "Miscellaneous Expenses", AccountType.Expense, NormalBalance.Debit),
        ("6570", "Loans / EMI & Interest", AccountType.Expense, NormalBalance.Debit),
        ("6580", "Education Expenses", AccountType.Expense, NormalBalance.Debit),
        ("6610", "Chit Discount / Foregone", AccountType.Expense, NormalBalance.Debit)
    ];

    public static IReadOnlyList<ChartOfAccount> GetBaselineAccounts() =>
        BaselineDefinitions
            .Select(d => ChartOfAccount.Create(
                d.Code,
                d.Name,
                d.Type,
                d.Balance,
                isSystemAccount: true,
                id: CreateDeterministicGuid(d.Code)))
            .ToList();

    public static IReadOnlyList<ChartOfAccount> GetMissingAccounts(IEnumerable<string> existingCodes)
    {
        var existingSet = new HashSet<string>(existingCodes, StringComparer.OrdinalIgnoreCase);
        return GetBaselineAccounts()
            .Where(a => !existingSet.Contains(a.Code))
            .ToList();
    }

    public static async Task<int> SeedAsync(IFinanceDbContext db, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);

        var existingCodes = await db.ChartOfAccounts
            .AsNoTracking()
            .Select(a => a.Code)
            .ToListAsync(cancellationToken);

        var missing = GetMissingAccounts(existingCodes);
        if (missing.Count == 0)
        {
            return 0;
        }

        db.ChartOfAccounts.AddRange(missing);
        await db.SaveChangesAsync(cancellationToken);
        return missing.Count;
    }

    private static Guid CreateDeterministicGuid(string code)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"SHAARADA-COA:{code}"));
        Span<byte> guidBytes = stackalloc byte[16];
        hash.AsSpan(0, 16).CopyTo(guidBytes);
        guidBytes[6] = (byte)((guidBytes[6] & 0x0F) | 0x50);
        guidBytes[8] = (byte)((guidBytes[8] & 0x3F) | 0x80);
        return new Guid(guidBytes);
    }
}
