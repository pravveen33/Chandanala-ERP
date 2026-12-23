using Chandanala.ERP.Domain.Administration.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
namespace Chandanala.ERP.Infrastructure.Persistence.Configurations.Administration;

public sealed class UserRoleConfiguration : IEntityTypeConfiguration<UserRole>
{
    public void Configure(EntityTypeBuilder<UserRole> builder)
    {
        builder.ToTable("UserRoles");
        builder.HasKey(x => x.Id);
        builder.HasIndex(x => new { x.UserId, x.RoleId })
            .IsUnique();
        builder.Property(x => x.IsActive)
            .HasDefaultValue(true);
    }
}
