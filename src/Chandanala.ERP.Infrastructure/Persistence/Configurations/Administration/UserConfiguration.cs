using Chandanala.ERP.Domain.Administration.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Administration;

public sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("Users");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.Username)
            .HasMaxLength(100)
            .IsRequired();
        builder.HasIndex(x => x.Username)
            .IsUnique();
        builder.Property(x => x.PasswordHash)
            .HasMaxLength(500)
            .IsRequired();
        builder.Property(x => x.IsActive)
            .HasDefaultValue(true);
    }
}
