using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularBlazor.Module.ERP.CRM.Core;
using ModularBlazor.Module.ERP.CRM.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.CRM.Core.StageAggregate;

namespace ModularBlazor.Module.ERP.CRM.Infrastructure.Data.Config;

public sealed class CompanyCopyConfiguration : IEntityTypeConfiguration<CompanyCopy>
{
    public void Configure(EntityTypeBuilder<CompanyCopy> company)
    {
        company.ToTable("companies");
        company.Property(c => c.Code).HasMaxLength(Rules.CompanyCodeMaxLength);
        company.Property(c => c.NameEn).HasMaxLength(Rules.NameMaxLength);
        company.Property(c => c.NameAr).HasMaxLength(Rules.NameMaxLength);
        company.Property(c => c.BaseCurrency).HasMaxLength(3);
        company.HasIndex(c => new { c.TenantId, c.Code }).IsUnique();
    }
}

public sealed class PipelineStageConfiguration : IEntityTypeConfiguration<PipelineStage>
{
    public void Configure(EntityTypeBuilder<PipelineStage> stage)
    {
        stage.ToTable("pipeline_stages");
        stage.Property(s => s.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        stage.Property(s => s.Code).HasMaxLength(Rules.CodeMaxLength);
        stage.Property(s => s.NameEn).HasMaxLength(Rules.NameMaxLength);
        stage.Property(s => s.NameAr).HasMaxLength(Rules.NameMaxLength);
        stage.Property(s => s.Kind).HasConversion<string>().HasMaxLength(10);
        stage.Property(s => s.Probability).HasPrecision(5, 2);
        stage.Property(s => s.Version).IsConcurrencyToken();
        stage.HasIndex(s => new { s.TenantId, s.CompanyCode, s.Code }).IsUnique();
    }
}

public sealed class LostReasonConfiguration : IEntityTypeConfiguration<LostReason>
{
    public void Configure(EntityTypeBuilder<LostReason> reason)
    {
        reason.ToTable("lost_reasons");
        reason.Property(r => r.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        reason.Property(r => r.Code).HasMaxLength(Rules.CodeMaxLength);
        reason.Property(r => r.NameEn).HasMaxLength(Rules.NameMaxLength);
        reason.Property(r => r.NameAr).HasMaxLength(Rules.NameMaxLength);
        reason.Property(r => r.Version).IsConcurrencyToken();
        reason.HasIndex(r => new { r.TenantId, r.CompanyCode, r.Code }).IsUnique();
    }
}
