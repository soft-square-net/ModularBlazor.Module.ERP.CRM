using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularBlazor.Module.ERP.CRM.Core;
using ModularBlazor.Module.ERP.CRM.Core.OpportunityAggregate;

namespace ModularBlazor.Module.ERP.CRM.Infrastructure.Data.Config;

public sealed class OpportunityConfiguration : IEntityTypeConfiguration<Opportunity>
{
    public void Configure(EntityTypeBuilder<Opportunity> o)
    {
        o.ToTable("opportunities");
        o.Property(x => x.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        o.Property(x => x.Title).HasMaxLength(Opportunity.TitleMaxLength);
        o.Property(x => x.CustomerNumber).HasMaxLength(20);
        o.Property(x => x.Amount).HasPrecision(18, 2);
        o.Property(x => x.Currency).HasMaxLength(3);
        o.Property(x => x.StageCode).HasMaxLength(Rules.CodeMaxLength);
        o.Property(x => x.StageKind).HasConversion<string>().HasMaxLength(10);
        o.Property(x => x.Probability).HasPrecision(5, 2);
        o.Property(x => x.LostReasonCode).HasMaxLength(20);
        o.Property(x => x.Owner).HasMaxLength(100);
        o.Property(x => x.Notes).HasMaxLength(Opportunity.NotesMaxLength);
        o.Property(x => x.Version).IsConcurrencyToken();
        o.Property(x => x.QuotationCustomer).HasMaxLength(20);
        o.Property(x => x.QuotationState).HasConversion<string>().HasMaxLength(20).HasDefaultValue(QuotationState.None);
        o.Property(x => x.QuotationMessage).HasMaxLength(500);
        o.Property(x => x.QuotationNumber).HasMaxLength(50);
        o.Ignore(x => x.Weighted);
        o.HasIndex(x => x.Key).IsUnique();
        o.HasIndex(x => new { x.TenantId, x.CompanyCode, x.StageCode });
        o.HasIndex(x => new { x.TenantId, x.CompanyCode, x.LeadId });
        o.OwnsMany(x => x.Moves, move =>
        {
            move.ToTable("opportunity_moves");
            move.WithOwner().HasForeignKey("OpportunityId");
            move.HasKey(m => m.Id);
            move.Property(m => m.FromStage).HasMaxLength(Rules.CodeMaxLength);
            move.Property(m => m.ToStage).HasMaxLength(Rules.CodeMaxLength);
            move.Property(m => m.By).HasMaxLength(100);
            move.Property(m => m.Note).HasMaxLength(500);
        });
        o.Navigation(x => x.Moves).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
