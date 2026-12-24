using Chandanala.ERP.Domain.Finance.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Finance;

public sealed class ExpenseBudgetConfiguration : IEntityTypeConfiguration<ExpenseBudget>
{
    public void Configure(EntityTypeBuilder<ExpenseBudget> builder)
    {
        builder.ToTable("expense_budgets", "finance");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.FiscalYear).HasMaxLength(20).IsRequired();
        builder.Property(x => x.BudgetAmount).HasPrecision(18, 2);

        builder.HasIndex(x => new { x.ExpenseAccountId, x.FiscalYear, x.Month }).IsUnique();

        builder.HasOne<ChartOfAccount>()
            .WithMany()
            .HasForeignKey(x => x.ExpenseAccountId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
