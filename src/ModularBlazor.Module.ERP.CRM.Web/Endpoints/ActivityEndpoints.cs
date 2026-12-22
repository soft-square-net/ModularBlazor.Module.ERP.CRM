using ModularBlazor.Module.ERP.CRM.UseCases.Activities;

namespace ModularBlazor.Module.ERP.CRM.Web.Endpoints;

/// <summary>A company's calls, meetings, tasks and notes about leads and opportunities.</summary>
public static class ActivityEndpoints
{
    public sealed record ActivityEdit(int Version, ActivityInput Input);
    public sealed record DoneChange(int Version, bool Done);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", ListAsync).RequirePermission(CrmPermissions.ActivityRead).WithName("Crm_ListActivities");
        group.MapGet("/{company}/{id:int}", GetAsync).RequirePermission(CrmPermissions.ActivityRead).WithName("Crm_GetActivity");
        group.MapPost("/{company}", CreateAsync).RequirePermission(CrmPermissions.ActivityWrite).WithName("Crm_CreateActivity");
        group.MapPut("/{company}/{id:int}", UpdateAsync).RequirePermission(CrmPermissions.ActivityWrite).WithName("Crm_UpdateActivity");
        group.MapPost("/{company}/{id:int}/done", SetDoneAsync).RequirePermission(CrmPermissions.ActivityWrite).WithName("Crm_SetActivityDone");
    }

    private static async Task<Results<Ok<PagedActivitiesDto>, ProblemHttpResult>> ListAsync(
        string company, ISender sender, CancellationToken ct, string? kind = null, string? state = null, string? owner = null, string? search = null, int? leadId = null, int? opportunityId = null,
        int skip = 0, int take = 0) =>
        (await sender.Send(new ListActivitiesQuery(company, kind, state, owner, search, leadId, opportunityId, skip, take), ct)).ToOkResult();

    private static async Task<Results<Ok<ActivityDto>, ProblemHttpResult>> GetAsync(string company, int id, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetActivityQuery(company, id), ct)).ToOkResult();

    private static async Task<Results<Created<ActivityDto>, ProblemHttpResult>> CreateAsync(string company, ActivityInput input, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateActivityCommand(company, input), ct)).ToCreatedResult(a => $"activities/{a.CompanyCode}/{a.Id}");

    private static async Task<Results<Ok<ActivityDto>, ProblemHttpResult>> UpdateAsync(string company, int id, ActivityEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateActivityCommand(company, id, b.Version, b.Input), ct)).ToOkResult();

    private static async Task<Results<Ok<ActivityDto>, ProblemHttpResult>> SetDoneAsync(string company, int id, DoneChange b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new SetActivityDoneCommand(company, id, b.Version, b.Done), ct)).ToOkResult();
}
