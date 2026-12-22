using ModularBlazor.Module.ERP.CRM.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.CRM.Core.StageAggregate;
using ModularBlazor.Module.ERP.CRM.UseCases.Companies;

namespace ModularBlazor.Module.ERP.CRM.UseCases.Setup;

/// <summary>The words the API uses for a stage's kind: "open", "won" or "lost".</summary>
public static class StageWords
{
    public static string Name(StageKind kind) => kind switch { StageKind.Won => "won", StageKind.Lost => "lost", _ => "open" };

    public static StageKind Kind(string? word) => (word ?? "").Trim().ToLowerInvariant() switch
    {
        "open" => StageKind.Open,
        "won" => StageKind.Won,
        "lost" => StageKind.Lost,
        _ => throw new DomainException("A stage is open, won or lost.")
    };
}

public sealed record StageDto(string CompanyCode, string Code, string NameEn, string NameAr, string Kind, int Order, decimal Probability, bool IsActive, int Version)
{
    public static StageDto Of(PipelineStage s) => new(s.CompanyCode, s.Code, s.NameEn, s.NameAr, StageWords.Name(s.Kind), s.Order, s.Probability, s.IsActive, s.Version);
}

public sealed record StageInput(string? NameEn, string? NameAr, string? Kind, int Order, decimal Probability)
{
    internal StageDetails ToDetails() => new(NameEn, NameAr, StageWords.Kind(Kind), Order, Probability);
}

public sealed record ListStagesQuery(string Company) : IQuery<Result<IReadOnlyList<StageDto>>>;

public sealed class ListStagesHandler(IReadRepository<PipelineStage> stages, CompanyDirectory companies) : IQueryHandler<ListStagesQuery, Result<IReadOnlyList<StageDto>>>
{
    public async ValueTask<Result<IReadOnlyList<StageDto>>> Handle(ListStagesQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, IReadOnlyList<StageDto>>();
        return Result<IReadOnlyList<StageDto>>.Success([.. (await stages.ListAsync(new StagesOfCompanySpec(company.Value.Code), ct)).Select(StageDto.Of)]);
    }
}

public sealed record CreateStageCommand(string Company, string Code, StageInput Input) : ICommand<Result<StageDto>>;

public sealed class CreateStageHandler(IRepository<PipelineStage> stages, CompanyDirectory companies) : ICommandHandler<CreateStageCommand, Result<StageDto>>
{
    public async ValueTask<Result<StageDto>> Handle(CreateStageCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, StageDto>();
        var stage = PipelineStage.Create(company.Value.Code, command.Code, command.Input.ToDetails());
        if (await stages.FirstOrDefaultAsync(new StageByCodeSpec(stage.CompanyCode, stage.Code), ct) is not null)
            return Result<StageDto>.Conflict($"The stage {stage.Code} already exists in {stage.CompanyCode}.");
        await stages.AddAsync(stage, ct);
        return StageDto.Of(stage);
    }
}

public sealed record UpdateStageCommand(string Company, string Code, int Version, StageInput Input, bool IsActive) : ICommand<Result<StageDto>>;

/// <summary>Changes a stage. A company always keeps at least one active won stage and one active lost stage, so a deal can always be closed.</summary>
public sealed class UpdateStageHandler(IRepository<PipelineStage> stages) : ICommandHandler<UpdateStageCommand, Result<StageDto>>
{
    public async ValueTask<Result<StageDto>> Handle(UpdateStageCommand command, CancellationToken ct)
    {
        var company = command.Company.Trim().ToUpperInvariant();
        var code = command.Code.Trim().ToUpperInvariant();
        var stage = await stages.FirstOrDefaultAsync(new StageByCodeSpec(company, code), ct);
        if (stage is null) return Result<StageDto>.NotFound($"There is no stage {command.Code} in {command.Company}.");
        if (stage.Version != command.Version) return Result<StageDto>.Conflict(Stale.Message($"The stage {code}"));

        var details = command.Input.ToDetails();
        var others = (await stages.ListAsync(new StagesOfCompanySpec(company), ct)).Where(s => s.Code != code && s.IsActive).ToList();
        foreach (var kind in new[] { StageKind.Won, StageKind.Lost })
        {
            var stays = others.Any(s => s.Kind == kind) || (command.IsActive && details.Kind == kind);
            var needed = others.Any(s => s.Kind == kind) || (stage.IsActive && stage.Kind == kind);
            if (needed && !stays) return Result<StageDto>.Conflict($"A company needs at least one active {StageWords.Name(kind)} stage.");
        }

        stage.Update(details, command.IsActive);
        await stages.UpdateAsync(stage, ct);
        return StageDto.Of(stage);
    }
}
