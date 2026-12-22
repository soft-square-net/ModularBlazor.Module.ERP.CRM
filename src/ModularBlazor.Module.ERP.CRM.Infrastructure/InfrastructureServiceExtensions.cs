using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.CRM.Infrastructure.Data;
using ModularBlazor.Module.ERP.CRM.Infrastructure.Http;
using ModularBlazor.Module.ERP.CRM.UseCases;

namespace ModularBlazor.Module.ERP.CRM.Infrastructure;

public static class InfrastructureServiceExtensions
{
    /// <summary>
    /// The module's data access, in the module's own container: the tenant DbContext, and through it
    /// <c>IRepository&lt;T&gt;</c> / <c>IReadRepository&lt;T&gt;</c> for every aggregate root, and the integration events
    /// (outbox to publish, inbox the host delivers subscribed events to). The connection comes from the tenant.
    /// </summary>
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services)
    {
        services.AddTenantDbContext<CrmDbContext>();
        services.AddIntegrationEvents<CrmDbContext>(o => o.Source = "erp-crm");
        services.AddHttpContextAccessor();
        services.AddHttpClient<ICompanyLookup, MasterDataCompanyLookup>();
        services.AddHttpClient<ICustomerService, MasterDataCustomerService>();
        return services;
    }
}
