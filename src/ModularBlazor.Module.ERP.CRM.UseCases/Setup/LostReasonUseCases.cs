using ModularBlazor.Module.ERP.CRM.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.CRM.Core.StageAggregate;
using ModularBlazor.Module.ERP.CRM.UseCases.Companies;

namespace ModularBlazor.Module.ERP.CRM.UseCases.Setup;

public sealed record LostReasonDto(string CompanyCode, string Code, string NameEn, string NameAr, bool IsActive, int Version)
{
    public static LostReasonDto Of(LostReason r) => new(r.CompanyCode, r.Code, r.NameEn, r.NameAr, r.IsActive, r.Version);
}

public sealed record LostReasonInput(string? NameEn, string? NameAr);

public sealed record ListLostReasonsQuery(string Company) : IQuery<Result<IReadOnlyList<LostReasonDto>>>;

public sealed class ListLostReasonsHandler(IReadRepository<LostReason> reasons, CompanyDirectory companies) : IQueryHandler<ListLostReasonsQuery, Result<IReadOnlyList<LostReasonDto>>>
{
    public async ValueTask<Result<IReadOnlyList<LostReasonDto>>> Handle(ListLostReasonsQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, IReadOnlyList<LostReasonDto>>();
        return Result<IReadOnlyList<LostReasonDto>>.Success([.. (await reasons.ListAsync(new LostReasonsOfCompanySpec(company.Value.Code), ct)).Select(LostReasonDto.Of)]);
    }
}

public sealed record CreateLostReasonCommand(string Company, string Code, LostReasonInput Input) : ICommand<Result<LostReasonDto>>;

public sealed class CreateLostReasonHandler(IRepository<LostReason> reasons, CompanyDirectory companies) : ICommandHandler<CreateLostReasonCommand, Result<LostReasonDto>>
{
    public async ValueTask<Result<LostReasonDto>> Handle(CreateLostReasonCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, LostReasonDto>();
        var reason = LostReason.Create(company.Value.Code, command.Code, command.Input.NameEn, command.Input.NameAr);
        if (await reasons.FirstOrDefaultAsync(new LostReasonByCodeSpec(reason.CompanyCode, reason.Code), ct) is not null)
            return Result<LostReasonDto>.Conflict($"The reason {reason.Code} already exists in {reason.CompanyCode}.");
        await reasons.AddAsync(reason, ct);
        return LostReasonDto.Of(reason);
    }
}

public sealed record UpdateLostReasonCommand(string Company, string Code, int Version, LostReasonInput Input, bool IsActive) : ICommand<Result<LostReasonDto>>;

public sealed class UpdateLostReasonHandler(IRepository<LostReason> reasons) : ICommandHandler<UpdateLostReasonCommand, Result<LostReasonDto>>
{
    public async ValueTask<Result<LostReasonDto>> Handle(UpdateLostReasonCommand command, CancellationToken ct)
    {
        var reason = await reasons.FirstOrDefaultAsync(new LostReasonByCodeSpec(command.Company.Trim().ToUpperInvariant(), command.Code.Trim().ToUpperInvariant()), ct);
        if (reason is null) return Result<LostReasonDto>.NotFound($"There is no reason {command.Code} in {command.Company}.");
        if (reason.Version != command.Version) return Result<LostReasonDto>.Conflict(Stale.Message($"The reason {reason.Code}"));
        reason.Update(command.Input.NameEn, command.Input.NameAr, command.IsActive);
        await reasons.UpdateAsync(reason, ct);
        return LostReasonDto.Of(reason);
    }
}
