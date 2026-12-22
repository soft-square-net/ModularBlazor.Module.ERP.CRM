using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularBlazor.Module.ERP.CRM.Core;
using ModularBlazor.Module.ERP.CRM.Core.LeadAggregate;

namespace ModularBlazor.Module.ERP.CRM.Infrastructure.Data.Config;

public sealed class LeadConfiguration : IEntityTypeConfiguration<Lead>
{
    public void Configure(EntityTypeBuilder<Lead> lead)
    {
        lead.ToTable("leads");
        lead.Property(l => l.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        lead.Property(l => l.Kind).HasConversion<string>().HasMaxLength(10);
        lead.Property(l => l.Status).HasConversion<string>().HasMaxLength(20);
        lead.Property(l => l.Name).HasMaxLength(Rules.NameMaxLength);
        lead.Property(l => l.OrganizationName).HasMaxLength(Rules.NameMaxLength);
        lead.Property(l => l.Source).HasMaxLength(20);
        lead.Property(l => l.Phone).HasMaxLength(30);
        lead.Property(l => l.Email).HasMaxLength(254);
        lead.Property(l => l.Owner).HasMaxLength(Lead.OwnerMaxLength);
        lead.Property(l => l.Notes).HasMaxLength(Lead.NotesMaxLength);
        lead.Property(l => l.DisqualifiedReason).HasMaxLength(Lead.ReasonMaxLength);
        lead.Property(l => l.CustomerNumber).HasMaxLength(20);
        lead.Property(l => l.Version).IsConcurrencyToken();
        lead.HasIndex(l => new { l.TenantId, l.CompanyCode, l.Status, l.CreatedAt });
        lead.HasIndex(l => new { l.TenantId, l.CompanyCode, l.Owner });
        lead.OwnsMany(l => l.Contacts, contact =>
        {
            contact.ToTable("lead_contacts");
            contact.WithOwner().HasForeignKey("LeadId");
            contact.HasKey(c => c.Id);
            contact.Property(c => c.Name).HasMaxLength(Rules.NameMaxLength);
            contact.Property(c => c.Title).HasMaxLength(100);
            contact.Property(c => c.Phone).HasMaxLength(30);
            contact.Property(c => c.Email).HasMaxLength(254);
        });
        lead.Navigation(l => l.Contacts).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
