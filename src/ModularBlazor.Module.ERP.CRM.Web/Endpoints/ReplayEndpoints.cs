using ModularBlazor.Module.ERP.CRM.UseCases.Opportunities;

namespace ModularBlazor.Module.ERP.CRM.Web.Endpoints;

/// <summary>Sends a company's opportunities again for a module that joined late.</summary>
public static class ReplayEndpoints
{
    public static void Map(IEndpointRouteBuilder group) =>
        group.MapPost("/{company}", ReplayAsync).RequirePermission(CrmPermissions.Replay).WithName("Crm_Replay");

    private static async Task<Results<Ok<ReplayDto>, ProblemHttpResult>> ReplayAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ReplayCommand(company), ct)).ToOkResult();
}
