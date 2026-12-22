using ModularBlazor.Module.ERP.CRM.UseCases.Pipeline;

namespace ModularBlazor.Module.ERP.CRM.Web.Endpoints;

/// <summary>The company's pipeline figures and their Excel file.</summary>
public static class PipelineEndpoints
{
    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", GetAsync).RequirePermission(CrmPermissions.OpportunityRead).WithName("Crm_GetPipeline");
        group.MapGet("/{company}/export", ExportAsync).RequirePermission(CrmPermissions.OpportunityRead).WithName("Crm_ExportPipeline");
    }

    private static async Task<Results<Ok<PipelineDto>, ProblemHttpResult>> GetAsync(string company, ISender sender, CancellationToken ct, string? owner = null, DateOnly? from = null, DateOnly? to = null) =>
        (await sender.Send(new GetPipelineQuery(company, owner, from, to), ct)).ToOkResult();

    private static async Task<Results<Ok<ExportDto>, ProblemHttpResult>> ExportAsync(
        string company, ISender sender, CancellationToken ct, string? owner = null, DateOnly? from = null, DateOnly? to = null, bool arabic = false) =>
        (await sender.Send(new ExportPipelineQuery(company, owner, from, to, arabic), ct)).ToOkResult();
}
