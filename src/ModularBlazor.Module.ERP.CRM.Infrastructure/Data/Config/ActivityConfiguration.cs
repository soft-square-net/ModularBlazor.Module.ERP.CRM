using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularBlazor.Module.ERP.CRM.Core;
using ModularBlazor.Module.ERP.CRM.Core.ActivityAggregate;

namespace ModularBlazor.Module.ERP.CRM.Infrastructure.Data.Config;

public sealed class ActivityConfiguration : IEntityTypeConfiguration<Activity>
{
    public void Configure(EntityTypeBuilder<Activity> a)
    {
        a.ToTable("activities");
        a.Property(x => x.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        a.Property(x => x.Kind).HasConversion<string>().HasMaxLength(10);
        a.Property(x => x.Subject).HasMaxLength(Activity.SubjectMaxLength);
        a.Property(x => x.Notes).HasMaxLength(Activity.NotesMaxLength);
        a.Property(x => x.Owner).HasMaxLength(Activity.OwnerMaxLength);
        a.Property(x => x.Version).IsConcurrencyToken();
        a.HasIndex(x => new { x.TenantId, x.CompanyCode, x.IsDone, x.DueDate });
        a.HasIndex(x => new { x.TenantId, x.CompanyCode, x.LeadId });
        a.HasIndex(x => new { x.TenantId, x.CompanyCode, x.OpportunityId });
    }
}
