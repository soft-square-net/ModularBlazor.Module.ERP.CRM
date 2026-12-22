using ModularBlazor.Module.ERP.CRM.UseCases.Opportunities;

namespace ModularBlazor.Module.ERP.CRM.Web.Endpoints;

/// <summary>A company's opportunities and their stage moves.</summary>
public static class OpportunityEndpoints
{
    public sealed record OpportunityEdit(int Version, OpportunityInput Input);
    public sealed record QuotationRequestBody(int Version, QuotationRequestInput Input);
    public sealed record StageChange(int Version, string Stage, string? LostReason, string? Note);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", ListAsync).RequirePermission(CrmPermissions.OpportunityRead).WithName("Crm_ListOpportunities");
        group.MapGet("/{company}/{id:int}", GetAsync).RequirePermission(CrmPermissions.OpportunityRead).WithName("Crm_GetOpportunity");
        group.MapPost("/{company}", CreateAsync).RequirePermission(CrmPermissions.OpportunityWrite).WithName("Crm_CreateOpportunity");
        group.MapPut("/{company}/{id:int}", UpdateAsync).RequirePermission(CrmPermissions.OpportunityWrite).WithName("Crm_UpdateOpportunity");
        group.MapPost("/{company}/{id:int}/quotation", RequestQuotationAsync).RequirePermission(CrmPermissions.OpportunityWrite).WithName("Crm_RequestQuotation");
        group.MapPost("/{company}/{id:int}/move", MoveAsync).RequirePermission(CrmPermissions.OpportunityWrite).WithName("Crm_MoveOpportunity");
    }

    private static async Task<Results<Ok<PagedOpportunitiesDto>, ProblemHttpResult>> ListAsync(
        string company, ISender sender, CancellationToken ct, string? stage = null, string? status = null, string? owner = null, string? search = null, int? leadId = null, int skip = 0, int take = 0) =>
        (await sender.Send(new ListOpportunitiesQuery(company, stage, status, owner, search, leadId, skip, take), ct)).ToOkResult();

    private static async Task<Results<Ok<OpportunityDto>, ProblemHttpResult>> GetAsync(string company, int id, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetOpportunityQuery(company, id), ct)).ToOkResult();

    private static async Task<Results<Created<OpportunityDto>, ProblemHttpResult>> CreateAsync(string company, OpportunityInput input, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateOpportunityCommand(company, input), ct)).ToCreatedResult(o => $"opportunities/{o.CompanyCode}/{o.Id}");

    private static async Task<Results<Ok<OpportunityDto>, ProblemHttpResult>> UpdateAsync(string company, int id, OpportunityEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateOpportunityCommand(company, id, b.Version, b.Input), ct)).ToOkResult();

    private static async Task<Results<Ok<OpportunityDto>, ProblemHttpResult>> RequestQuotationAsync(string company, int id, QuotationRequestBody b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new RequestQuotationCommand(company, id, b.Version, b.Input), ct)).ToOkResult();

    private static async Task<Results<Ok<OpportunityDto>, ProblemHttpResult>> MoveAsync(string company, int id, StageChange b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new MoveOpportunityCommand(company, id, b.Version, b.Stage, b.LostReason, b.Note), ct)).ToOkResult();
}
