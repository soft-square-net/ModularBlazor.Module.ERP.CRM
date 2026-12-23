using Carter;
using ModularBlazor.Module.ERP.CRM.Web.Endpoints;

namespace ModularBlazor.Module.ERP.CRM.Web;

public sealed class CrmRoutes : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // Problem details for domain rules and lost races, on the module's own groups (module code, unloads with it).
        // One tag keeps one typed client (CrmClient) for the module.
        SetupEndpoints.Map(app.MapGroup("/setup").WithTags("Crm").AddEndpointFilter<CrmProblemsFilter>());
        ActivityEndpoints.Map(app.MapGroup("/activities").WithTags("Crm").AddEndpointFilter<CrmProblemsFilter>());
        OpportunityEndpoints.Map(app.MapGroup("/opportunities").WithTags("Crm").AddEndpointFilter<CrmProblemsFilter>());
        PipelineEndpoints.Map(app.MapGroup("/pipeline").WithTags("Crm").AddEndpointFilter<CrmProblemsFilter>());
        ReplayEndpoints.Map(app.MapGroup("/replay").WithTags("Crm").AddEndpointFilter<CrmProblemsFilter>());
        LeadEndpoints.Map(app.MapGroup("/leads").WithTags("Crm").AddEndpointFilter<CrmProblemsFilter>());
    }
}
