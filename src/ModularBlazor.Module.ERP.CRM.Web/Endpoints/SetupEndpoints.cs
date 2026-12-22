using ModularBlazor.Module.ERP.CRM.UseCases.Setup;

namespace ModularBlazor.Module.ERP.CRM.Web.Endpoints;

/// <summary>A company's pipeline stages and lost reasons.</summary>
public static class SetupEndpoints
{
    public sealed record NewStage(string Code, StageInput Input);
    public sealed record StageEdit(int Version, StageInput Input, bool IsActive);
    public sealed record NewReason(string Code, LostReasonInput Input);
    public sealed record ReasonEdit(int Version, LostReasonInput Input, bool IsActive);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapPost("/{company}/defaults", UseDefaultsAsync).RequirePermission(CrmPermissions.SetupWrite).WithName("Crm_UseDefaults");
        group.MapGet("/{company}/stages", ListStagesAsync).RequirePermission(CrmPermissions.SetupRead).WithName("Crm_ListStages");
        group.MapPost("/{company}/stages", CreateStageAsync).RequirePermission(CrmPermissions.SetupWrite).WithName("Crm_CreateStage");
        group.MapPut("/{company}/stages/{code}", UpdateStageAsync).RequirePermission(CrmPermissions.SetupWrite).WithName("Crm_UpdateStage");
        group.MapGet("/{company}/lost-reasons", ListReasonsAsync).RequirePermission(CrmPermissions.SetupRead).WithName("Crm_ListLostReasons");
        group.MapPost("/{company}/lost-reasons", CreateReasonAsync).RequirePermission(CrmPermissions.SetupWrite).WithName("Crm_CreateLostReason");
        group.MapPut("/{company}/lost-reasons/{code}", UpdateReasonAsync).RequirePermission(CrmPermissions.SetupWrite).WithName("Crm_UpdateLostReason");
    }

    private static async Task<Results<Ok<DefaultsDto>, ProblemHttpResult>> UseDefaultsAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UseDefaultsCommand(company), ct)).ToOkResult();

    private static async Task<Results<Ok<IReadOnlyList<StageDto>>, ProblemHttpResult>> ListStagesAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListStagesQuery(company), ct)).ToOkResult();

    private static async Task<Results<Created<StageDto>, ProblemHttpResult>> CreateStageAsync(string company, NewStage b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateStageCommand(company, b.Code, b.Input), ct)).ToCreatedResult(s => $"setup/{s.CompanyCode}/stages/{s.Code}");

    private static async Task<Results<Ok<StageDto>, ProblemHttpResult>> UpdateStageAsync(string company, string code, StageEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateStageCommand(company, code, b.Version, b.Input, b.IsActive), ct)).ToOkResult();

    private static async Task<Results<Ok<IReadOnlyList<LostReasonDto>>, ProblemHttpResult>> ListReasonsAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListLostReasonsQuery(company), ct)).ToOkResult();

    private static async Task<Results<Created<LostReasonDto>, ProblemHttpResult>> CreateReasonAsync(string company, NewReason b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateLostReasonCommand(company, b.Code, b.Input), ct)).ToCreatedResult(r => $"setup/{r.CompanyCode}/lost-reasons/{r.Code}");

    private static async Task<Results<Ok<LostReasonDto>, ProblemHttpResult>> UpdateReasonAsync(string company, string code, ReasonEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateLostReasonCommand(company, code, b.Version, b.Input, b.IsActive), ct)).ToOkResult();
}
