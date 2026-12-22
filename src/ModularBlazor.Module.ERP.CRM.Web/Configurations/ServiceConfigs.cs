using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.CRM.Infrastructure;
using ModularBlazor.Module.ERP.CRM.UseCases;
using ModularBlazor.Module.ERP.CRM.UseCases.Companies;
using ModularBlazor.Module.ERP.CRM.UseCases.Opportunities;

namespace ModularBlazor.Module.ERP.CRM.Web.Configurations;

public static class ServiceConfigs
{
    public static IServiceCollection AddServiceConfigs(this IServiceCollection services, IConfiguration settings)
    {
        services.Configure<CrmOptions>(settings.GetSection("Crm"));
        services.AddInfrastructureServices();
        services.AddScoped<CompanyDirectory>();
        services.TryAddSingleton(TimeProvider.System);

        // Integration event handlers, by pattern; the same patterns are the manifest's Subscriptions.
        services.AddIntegrationHandler<CompanyChangedHandler>(CrmEvents.CompanyChanged);
        services.AddIntegrationHandler<QuotationAnsweredHandler>(CrmEvents.QuotationAnswered);
        services.AddIntegrationHandler<QuotationOrderApprovedHandler>(CrmEvents.QuotationOrderApproved);

        services.AddMediatorSourceGen();
        return services;
    }
}
