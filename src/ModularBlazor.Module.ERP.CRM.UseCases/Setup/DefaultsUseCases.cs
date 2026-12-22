using ModularBlazor.Module.ERP.CRM.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.CRM.Core.StageAggregate;
using ModularBlazor.Module.ERP.CRM.UseCases.Companies;

namespace ModularBlazor.Module.ERP.CRM.UseCases.Setup;

/// <summary>What a company starts with when it has set up nothing: a common six-step pipeline and five lost reasons, all of which it can change.</summary>
public static class DefaultPipeline
{
    public static IReadOnlyList<(string Code, StageDetails Details)> Stages { get; } =
    [
        ("NEW", new("New", "جديدة", StageKind.Open, 1, 10)),
        ("QUALIFIED", new("Qualified", "مؤهلة", StageKind.Open, 2, 25)),
        ("PROPOSAL", new("Proposal", "عرض سعر", StageKind.Open, 3, 50)),
        ("NEGOTIATION", new("Negotiation", "تفاوض", StageKind.Open, 4, 75)),
        ("WON", new("Won", "مكسوبة", StageKind.Won, 5, 100)),
        ("LOST", new("Lost", "مفقودة", StageKind.Lost, 6, 0))
    ];

    public static IReadOnlyList<(string Code, string NameEn, string NameAr)> Reasons { get; } =
    [
        ("PRICE", "Price too high", "السعر مرتفع"),
        ("COMPETITOR", "Chose a competitor", "اختار منافسًا"),
        ("NO-BUDGET", "No budget", "لا توجد ميزانية"),
        ("NO-RESPONSE", "No response", "لا يوجد رد"),
        ("OTHER", "Other", "أخرى")
    ];
}

public sealed record DefaultsDto(IReadOnlyList<StageDto> Stages, IReadOnlyList<LostReasonDto> LostReasons);

public sealed record UseDefaultsCommand(string Company) : ICommand<Result<DefaultsDto>>;

/// <summary>
/// Gives a company the default stages and lost reasons, but only the part it has none of: it never changes or adds beside what the company already set up,
/// and asking twice does nothing the second time.
/// </summary>
public sealed class UseDefaultsHandler(IRepository<PipelineStage> stages, IRepository<LostReason> reasons, CompanyDirectory companies) : ICommandHandler<UseDefaultsCommand, Result<DefaultsDto>>
{
    public async ValueTask<Result<DefaultsDto>> Handle(UseDefaultsCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, DefaultsDto>();
        var code = company.Value.Code;

        var existingStages = await stages.ListAsync(new StagesOfCompanySpec(code), ct);
        if (existingStages.Count == 0)
            foreach (var (stageCode, details) in DefaultPipeline.Stages)
                await stages.AddAsync(PipelineStage.Create(code, stageCode, details), ct);

        var existingReasons = await reasons.ListAsync(new LostReasonsOfCompanySpec(code), ct);
        if (existingReasons.Count == 0)
            foreach (var (reasonCode, en, ar) in DefaultPipeline.Reasons)
                await reasons.AddAsync(LostReason.Create(code, reasonCode, en, ar), ct);

        var allStages = existingStages.Count == 0 ? [.. DefaultPipeline.Stages.Select(s => StageDto.Of(PipelineStage.Create(code, s.Code, s.Details)))] : existingStages.Select(StageDto.Of).ToList();
        var allReasons = existingReasons.Count == 0
            ? [.. DefaultPipeline.Reasons.Select(r => LostReasonDto.Of(LostReason.Create(code, r.Code, r.NameEn, r.NameAr)))]
            : existingReasons.Select(LostReasonDto.Of).ToList();
        return new DefaultsDto(allStages, allReasons);
    }
}
