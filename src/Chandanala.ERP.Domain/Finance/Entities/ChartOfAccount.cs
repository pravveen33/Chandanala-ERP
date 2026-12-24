using Chandanala.ERP.Domain.Common.Base;
using Chandanala.ERP.Domain.Finance.Enums;

namespace Chandanala.ERP.Domain.Finance.Entities;

public sealed class ChartOfAccount : AuditableEntity
{
    private ChartOfAccount()
    {
    }

    public string Code { get; private set; } = string.Empty;

    public string Name { get; private set; } = string.Empty;

    public AccountType AccountType { get; private set; }

    public NormalBalance NormalBalance { get; private set; }

    public Guid? ParentAccountId { get; private set; }

    public bool IsSystemAccount { get; private set; }

    public bool IsActive { get; private set; } = true;

    public static ChartOfAccount Create(
        string code,
        string name,
        AccountType accountType,
        NormalBalance normalBalance,
        Guid? parentAccountId = null,
        bool isSystemAccount = false,
        Guid? id = null)
    {
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Account code is required.", nameof(code));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Account name is required.", nameof(name));

        if (id == Guid.Empty)
            throw new ArgumentException("Id cannot be empty.", nameof(id));

        var account = new ChartOfAccount
        {
            Code = code.Trim(),
            Name = name.Trim(),
            AccountType = accountType,
            NormalBalance = normalBalance,
            ParentAccountId = parentAccountId,
            IsSystemAccount = isSystemAccount,
            IsActive = true
        };

        if (id.HasValue)
        {
            account.Id = id.Value;
        }

        return account;
    }

    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Account name is required.", nameof(name));

        Name = name.Trim();
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
