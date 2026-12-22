using ModularBlazor.Module.ERP.CRM.UseCases.Leads;

namespace ModularBlazor.Module.ERP.CRM.Web.Endpoints;

/// <summary>A company's leads and their contacts.</summary>
public static class LeadEndpoints
{
    public sealed record LeadEdit(int Version, LeadInput Input);
    public sealed record StatusChange(int Version, string Status, string? Reason);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", ListAsync).RequirePermission(CrmPermissions.LeadRead).WithName("Crm_ListLeads");
        group.MapGet("/{company}/{id:int}", GetAsync).RequirePermission(CrmPermissions.LeadRead).WithName("Crm_GetLead");
        group.MapPost("/{company}", CreateAsync).RequirePermission(CrmPermissions.LeadWrite).WithName("Crm_CreateLead");
        group.MapPut("/{company}/{id:int}", UpdateAsync).RequirePermission(CrmPermissions.LeadWrite).WithName("Crm_UpdateLead");
        group.MapPost("/{company}/{id:int}/status", ChangeStatusAsync).RequirePermission(CrmPermissions.LeadWrite).WithName("Crm_ChangeLeadStatus");
    }

    private static async Task<Results<Ok<PagedLeadsDto>, ProblemHttpResult>> ListAsync(
        string company, ISender sender, CancellationToken ct, string? status = null, string? owner = null, string? search = null, int skip = 0, int take = 0) =>
        (await sender.Send(new ListLeadsQuery(company, status, owner, search, skip, take), ct)).ToOkResult();

    private static async Task<Results<Ok<LeadDto>, ProblemHttpResult>> GetAsync(string company, int id, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetLeadQuery(company, id), ct)).ToOkResult();

    private static async Task<Results<Created<LeadDto>, ProblemHttpResult>> CreateAsync(string company, LeadInput input, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateLeadCommand(company, input), ct)).ToCreatedResult(l => $"leads/{l.CompanyCode}/{l.Id}");

    private static async Task<Results<Ok<LeadDto>, ProblemHttpResult>> UpdateAsync(string company, int id, LeadEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateLeadCommand(company, id, b.Version, b.Input), ct)).ToOkResult();

    private static async Task<Results<Ok<LeadDto>, ProblemHttpResult>> ChangeStatusAsync(string company, int id, StatusChange b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ChangeLeadStatusCommand(company, id, b.Version, b.Status, b.Reason), ct)).ToOkResult();
}
