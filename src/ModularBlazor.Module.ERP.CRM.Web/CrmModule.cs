using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Contracts;
using ModularBlazor.Module.ERP.CRM.Web.Configurations;

namespace ModularBlazor.Module.ERP.CRM.Web;

public sealed class CrmModule : IRuntimeModule
{
    public ModuleManifest Manifest { get; } = new("erp-crm", "CRM", "0.1.0", "erp-crm")
    {
        Description = "ERP CRM: the sales pipeline. Leads, opportunities and activities, converting a won opportunity into a Sales quotation. This slice has the pipeline stages and lost reasons of each company.",
        DefaultSettings = new Dictionary<string, string?> { ["Crm:ApiBaseUrl"] = "" },
        Permissions = CrmPermissions.All,
        Subscriptions = CrmEvents.Subscriptions
    };

    public void ConfigureServices(IServiceCollection services, IConfiguration settings) => services.AddServiceConfigs(settings);
}
