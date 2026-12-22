using System.Reflection;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Tenancy;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.CRM.Core.ActivityAggregate;
using ModularBlazor.Module.ERP.CRM.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.CRM.Core.LeadAggregate;
using ModularBlazor.Module.ERP.CRM.Core.OpportunityAggregate;
using ModularBlazor.Module.ERP.CRM.Core.StageAggregate;

namespace ModularBlazor.Module.ERP.CRM.Infrastructure.Data;

/// <summary>
/// The module's tenant data: schema "erp_crm" in each tenant's database (table prefix on engines without schemas). The platform's
/// <see cref="TenantDbContext"/> adds the tenant filter on every <c>ITenantOwned</c> entity, stamps the tenant on save and dispatches domain events.
/// The mappings are the <c>IEntityTypeConfiguration</c> classes in <c>Data/Config</c>; the migrations, one set per engine, are in <c>Data/Migrations/&lt;Provider&gt;</c>.
/// </summary>
public sealed class CrmDbContext(DbContextOptions<CrmDbContext> options, ITenantContext tenant) : TenantDbContext(options, tenant)
{
    protected override string Schema => "erp_crm";

    protected override bool UsesIntegrationEvents => true;

    public DbSet<CompanyCopy> Companies => Set<CompanyCopy>();
    public DbSet<PipelineStage> Stages => Set<PipelineStage>();
    public DbSet<LostReason> LostReasons => Set<LostReason>();
    public DbSet<Lead> Leads => Set<Lead>();
    public DbSet<Opportunity> Opportunities => Set<Opportunity>();
    public DbSet<Activity> Activities => Set<Activity>();

    protected override void ConfigureModel(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
}
