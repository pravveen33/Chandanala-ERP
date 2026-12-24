using Chandanala.ERP.Domain.Finance.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Finance;

public sealed class RecurringExpenseScheduleConfiguration : IEntityTypeConfiguration<RecurringExpenseSchedule>
{
    public void Configure(EntityTypeBuilder<RecurringExpenseSchedule> builder)
    {
        builder.ToTable("recurring_expense_schedules", "finance");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.Title).HasMaxLength(200).IsRequired();
        builder.Property(x => x.Frequency).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(x => x.ExpectedAmount).HasPrecision(18, 2);
        builder.Property(x => x.Remarks).HasMaxLength(500);

        builder.HasOne<ChartOfAccount>()
            .WithMany()
            .HasForeignKey(x => x.ExpenseAccountId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
