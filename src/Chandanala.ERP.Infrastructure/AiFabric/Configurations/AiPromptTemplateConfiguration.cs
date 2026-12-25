using Chandanala.ERP.Domain.AiFabric.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Chandanala.ERP.Infrastructure.AiFabric.Configurations;

public sealed class AiPromptTemplateConfiguration : IEntityTypeConfiguration<AiPromptTemplate>
{
    public void Configure(EntityTypeBuilder<AiPromptTemplate> builder)
    {
        builder.ToTable("ai_prompt_templates", "aifabric");
        builder.HasKey(x => x.Id);

        builder.Property(x => x.TemplateKey).HasColumnName("template_key").HasMaxLength(120).IsRequired();
        builder.Property(x => x.Version).HasColumnName("version").HasMaxLength(40).IsRequired();
        builder.Property(x => x.StaticPrefixText).IsRequired();
        builder.Property(x => x.ContentSha256).HasMaxLength(64).IsRequired();
        builder.Property(x => x.ApprovedBy).HasMaxLength(120);

        builder.HasIndex(x => new { x.TemplateKey, x.Version }).IsUnique();
    }
}
