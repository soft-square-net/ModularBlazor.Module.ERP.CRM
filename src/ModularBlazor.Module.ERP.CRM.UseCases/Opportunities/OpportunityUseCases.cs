using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.CRM.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.CRM.Core.LeadAggregate;
using ModularBlazor.Module.ERP.CRM.Core.OpportunityAggregate;
using ModularBlazor.Module.ERP.CRM.Core.StageAggregate;
using ModularBlazor.Module.ERP.CRM.UseCases.Companies;
using ModularBlazor.Module.ERP.CRM.UseCases.Leads;
using ModularBlazor.Module.ERP.CRM.UseCases.Setup;

namespace ModularBlazor.Module.ERP.CRM.UseCases.Opportunities;

/// <summary><c>erp-crm.opportunity-changed.v1</c>: the whole opportunity, each time one is created, changed or moved. <c>Key</c> is its identity for other modules.</summary>
public sealed record OpportunityChanged(
    Guid Key, string CompanyCode, string Title, int? LeadId, string? CustomerNumber, decimal Amount, string Currency, DateOnly? ExpectedClose, string StageCode, string StageKind,
    decimal Probability, decimal Weighted, string? LostReasonCode, string? Owner, int Version);

internal static class OpportunityEvents
{
    public static void Publish(IIntegrationEvents events, Opportunity o) => events.Publish(
        CrmEvents.OpportunityChanged,
        new OpportunityChanged(o.Key, o.CompanyCode, o.Title, o.LeadId, o.CustomerNumber, o.Amount, o.Currency, o.ExpectedClose, o.StageCode, StageWords.Name(o.StageKind), o.Probability, o.Weighted,
            o.LostReasonCode, o.Owner, o.Version),
        $"opportunity:{o.Key}");
}

public static class OpportunityWords
{
    /// <summary>What people read and say: O-000042.</summary>
    public static string Number(int id) => $"O-{id:000000}";
}

public sealed record StageMoveDto(string? FromStage, string ToStage, DateTimeOffset At, string? By, string? Note);

public sealed record OpportunityInput(string? Title, int? LeadId, string? CustomerNumber, decimal Amount, string? Currency, DateOnly? ExpectedClose, string? Owner, string? Notes, string? Stage)
{
    internal OpportunityDetails ToDetails(string? defaultOwner, string defaultCurrency) =>
        new(Title, LeadId, CustomerNumber, Amount, string.IsNullOrWhiteSpace(Currency) ? defaultCurrency : Currency, ExpectedClose, string.IsNullOrWhiteSpace(Owner) ? defaultOwner : Owner, Notes);
}

public sealed record OpportunitySummaryDto(
    int Id, string Number, string Title, int? LeadId, string? CustomerNumber, decimal Amount, string Currency, decimal Weighted, DateOnly? ExpectedClose, string StageCode, string StageKind, string? Owner)
{
    public static OpportunitySummaryDto Of(Opportunity o) =>
        new(o.Id, OpportunityWords.Number(o.Id), o.Title, o.LeadId, o.CustomerNumber, o.Amount, o.Currency, o.Weighted, o.ExpectedClose, o.StageCode, StageWords.Name(o.StageKind), o.Owner);
}

public sealed record OpportunityDto(
    int Id, string Number, string CompanyCode, string Title, int? LeadId, string? LeadName, string? LeadCustomerNumber, string? CustomerNumber, decimal Amount, string Currency, decimal Probability, decimal Weighted,
    DateOnly? ExpectedClose, string StageCode, string StageKind, string? LostReasonCode, string? Owner, string? Notes, DateTimeOffset CreatedAt, DateTimeOffset? ClosedAt,
    string QuotationState, string? QuotationCustomer, string? QuotationMessage, string? QuotationNumber, IReadOnlyList<StageMoveDto> Moves, int Version)
{
    public static OpportunityDto Of(Opportunity o, string? leadName = null, string? leadCustomerNumber = null) =>
        new(o.Id, OpportunityWords.Number(o.Id), o.CompanyCode, o.Title, o.LeadId, leadName, leadCustomerNumber, o.CustomerNumber, o.Amount, o.Currency, o.Probability, o.Weighted, o.ExpectedClose, o.StageCode,
            StageWords.Name(o.StageKind), o.LostReasonCode, o.Owner, o.Notes, o.CreatedAt, o.ClosedAt, o.QuotationState.ToString().ToLowerInvariant(), o.QuotationCustomer, o.QuotationMessage, o.QuotationNumber, [.. o.Moves.OrderBy(m => m.At).ThenBy(m => m.Id).Select(m => new StageMoveDto(m.FromStage, m.ToStage, m.At, m.By, m.Note))], o.Version);
}

public sealed record PagedOpportunitiesDto(IReadOnlyList<OpportunitySummaryDto> Items, int Total);

public sealed record ListOpportunitiesQuery(string Company, string? Stage, string? Status, string? Owner, string? Search, int? LeadId, int Skip, int Take) : IQuery<Result<PagedOpportunitiesDto>>;

public sealed class ListOpportunitiesHandler(IReadRepository<Opportunity> opportunities, CompanyDirectory companies, Microsoft.Extensions.Options.IOptions<CrmOptions> options, IAccessScopes access)
    : IQueryHandler<ListOpportunitiesQuery, Result<PagedOpportunitiesDto>>
{
    public async ValueTask<Result<PagedOpportunitiesDto>> Handle(ListOpportunitiesQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, PagedOpportunitiesDto>();
        var kind = string.IsNullOrWhiteSpace(query.Status) ? (StageKind?)null : StageWords.Kind(query.Status);
        var stage = string.IsNullOrWhiteSpace(query.Stage) ? null : query.Stage.Trim().ToUpperInvariant();
        var owner = string.Equals(query.Owner?.Trim(), "me", StringComparison.OrdinalIgnoreCase) ? access.UserId ?? "-" : query.Owner;
        var max = Math.Max(1, options.Value.MaxPageSize);
        var take = query.Take <= 0 ? Math.Min(50, max) : Math.Min(query.Take, max);
        var skip = Math.Max(0, query.Skip);
        var total = await opportunities.CountAsync(new OpportunitiesFilterSpec(company.Value.Code, stage, kind, owner, query.Search, query.LeadId), ct);
        var page = await opportunities.ListAsync(new OpportunitiesFilterSpec(company.Value.Code, stage, kind, owner, query.Search, query.LeadId, skip, take), ct);
        return new PagedOpportunitiesDto([.. page.Select(OpportunitySummaryDto.Of)], total);
    }
}

public sealed record GetOpportunityQuery(string Company, int Id) : IQuery<Result<OpportunityDto>>;

public sealed class GetOpportunityHandler(IReadRepository<Opportunity> opportunities, IReadRepository<Lead> leads) : IQueryHandler<GetOpportunityQuery, Result<OpportunityDto>>
{
    public async ValueTask<Result<OpportunityDto>> Handle(GetOpportunityQuery query, CancellationToken ct)
    {
        var code = query.Company.Trim().ToUpperInvariant();
        var o = await opportunities.FirstOrDefaultAsync(new OpportunityByIdSpec(code, query.Id), ct);
        if (o is null) return Result<OpportunityDto>.NotFound($"There is no opportunity {OpportunityWords.Number(query.Id)} in {query.Company}.");
        var lead = o.LeadId is { } id ? await leads.FirstOrDefaultAsync(new LeadByIdSpec(code, id), ct) : null;
        return OpportunityDto.Of(o, lead?.Name, lead?.CustomerNumber);
    }
}

public sealed record CreateOpportunityCommand(string Company, OpportunityInput Input) : ICommand<Result<OpportunityDto>>;

/// <summary>
/// Creates an opportunity in the given stage (the first open one when none is given), owned by whoever enters it. For a lead, the lead must not be disqualified, and a new or contacted
/// lead becomes qualified. A customer number is kept as typed: MasterData is asked about it when the quotation is made (C5).
/// </summary>
public sealed class CreateOpportunityHandler(
    IRepository<Opportunity> opportunities, IReadRepository<PipelineStage> stages, IRepository<Lead> leads, CompanyDirectory companies, IAccessScopes access, IIntegrationEvents events, TimeProvider clock)
    : ICommandHandler<CreateOpportunityCommand, Result<OpportunityDto>>
{
    public async ValueTask<Result<OpportunityDto>> Handle(CreateOpportunityCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, OpportunityDto>();
        var code = company.Value.Code;
        var all = await stages.ListAsync(new StagesOfCompanySpec(code), ct);
        var stage = string.IsNullOrWhiteSpace(command.Input.Stage)
            ? all.FirstOrDefault(s => s.IsActive && s.Kind == StageKind.Open)
            : all.FirstOrDefault(s => s.Code == command.Input.Stage.Trim().ToUpperInvariant());
        if (stage is null) return Result<OpportunityDto>.Invalid(new ValidationError("stage", string.IsNullOrWhiteSpace(command.Input.Stage) ? "Set up the pipeline stages first." : $"There is no stage {command.Input.Stage}."));

        string? leadName = null;
        var at = clock.GetUtcNow();
        if (command.Input.LeadId is { } leadId)
        {
            var lead = await leads.FirstOrDefaultAsync(new LeadByIdSpec(code, leadId), ct);
            if (lead is null) return Result<OpportunityDto>.Invalid(new ValidationError("leadId", $"There is no lead {LeadWords.Number(leadId)} in {code}."));
            if (lead.Status == LeadStatus.Disqualified) return Result<OpportunityDto>.Conflict($"The lead {LeadWords.Number(leadId)} is disqualified; reopen it first.");
            leadName = lead.Name;
            var opportunity = Opportunity.Create(code, command.Input.ToDetails(access.UserId, company.Value.BaseCurrency), stage, access.UserId, at);
            if (lead.Status is LeadStatus.New or LeadStatus.Contacted)
            {
                lead.ChangeStatus(LeadStatus.Qualified, null, at);
                await leads.UpdateAsync(lead, ct);
            }
            return await AddAsync(opportunity, leadName, ct);
        }
        return await AddAsync(Opportunity.Create(code, command.Input.ToDetails(access.UserId, company.Value.BaseCurrency), stage, access.UserId, at), leadName, ct);
    }

    private async Task<Result<OpportunityDto>> AddAsync(Opportunity o, string? leadName, CancellationToken ct)
    {
        OpportunityEvents.Publish(events, o); // before the save: the repository saves on add, and the event is written with it
        await opportunities.AddAsync(o, ct);
        return OpportunityDto.Of(o, leadName);
    }
}

public sealed record UpdateOpportunityCommand(string Company, int Id, int Version, OpportunityInput Input) : ICommand<Result<OpportunityDto>>;

/// <summary>Changes the details but never the stage (that is a move) or the lead.</summary>
public sealed class UpdateOpportunityHandler(IRepository<Opportunity> opportunities, IIntegrationEvents events) : ICommandHandler<UpdateOpportunityCommand, Result<OpportunityDto>>
{
    public async ValueTask<Result<OpportunityDto>> Handle(UpdateOpportunityCommand command, CancellationToken ct)
    {
        var o = await opportunities.FirstOrDefaultAsync(new OpportunityByIdSpec(command.Company.Trim().ToUpperInvariant(), command.Id), ct);
        if (o is null) return Result<OpportunityDto>.NotFound($"There is no opportunity {OpportunityWords.Number(command.Id)} in {command.Company}.");
        if (o.Version != command.Version) return Result<OpportunityDto>.Conflict(Stale.Message($"The opportunity {OpportunityWords.Number(o.Id)}"));
        if (command.Input.LeadId != o.LeadId) return Result<OpportunityDto>.Invalid(new ValidationError("leadId", "The lead of an opportunity cannot be changed."));
        o.Update(command.Input.ToDetails(o.Owner, o.Currency));
        OpportunityEvents.Publish(events, o);
        await opportunities.UpdateAsync(o, ct);
        return OpportunityDto.Of(o);
    }
}

public sealed record MoveOpportunityCommand(string Company, int Id, int Version, string Stage, string? LostReason, string? Note) : ICommand<Result<OpportunityDto>>;

public sealed class MoveOpportunityHandler(
    IRepository<Opportunity> opportunities, IReadRepository<PipelineStage> stages, IReadRepository<LostReason> reasons, IAccessScopes access, IIntegrationEvents events, TimeProvider clock)
    : ICommandHandler<MoveOpportunityCommand, Result<OpportunityDto>>
{
    public async ValueTask<Result<OpportunityDto>> Handle(MoveOpportunityCommand command, CancellationToken ct)
    {
        var code = command.Company.Trim().ToUpperInvariant();
        var o = await opportunities.FirstOrDefaultAsync(new OpportunityByIdSpec(code, command.Id), ct);
        if (o is null) return Result<OpportunityDto>.NotFound($"There is no opportunity {OpportunityWords.Number(command.Id)} in {command.Company}.");
        if (o.Version != command.Version) return Result<OpportunityDto>.Conflict(Stale.Message($"The opportunity {OpportunityWords.Number(o.Id)}"));
        var stage = await stages.FirstOrDefaultAsync(new StageByCodeSpec(code, (command.Stage ?? "").Trim().ToUpperInvariant()), ct);
        if (stage is null) return Result<OpportunityDto>.Invalid(new ValidationError("stage", $"There is no stage {command.Stage}."));
        if (stage.Kind == StageKind.Lost && !string.IsNullOrWhiteSpace(command.LostReason))
        {
            var reason = await reasons.FirstOrDefaultAsync(new LostReasonByCodeSpec(code, command.LostReason.Trim().ToUpperInvariant()), ct);
            if (reason is null || !reason.IsActive) return Result<OpportunityDto>.Invalid(new ValidationError("lostReason", $"There is no lost reason {command.LostReason} in use."));
        }
        o.MoveTo(stage, command.LostReason, command.Note, access.UserId, clock.GetUtcNow());
        OpportunityEvents.Publish(events, o);
        await opportunities.UpdateAsync(o, ct);
        return OpportunityDto.Of(o);
    }
}
