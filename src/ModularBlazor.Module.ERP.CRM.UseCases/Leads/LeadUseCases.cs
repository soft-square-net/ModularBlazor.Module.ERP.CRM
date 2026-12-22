using ModularBlazor.Module.ERP.CRM.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.CRM.Core.LeadAggregate;
using ModularBlazor.Module.ERP.CRM.UseCases.Companies;

namespace ModularBlazor.Module.ERP.CRM.UseCases.Leads;

/// <summary>The words the API uses for a lead's kind and status.</summary>
public static class LeadWords
{
    public static string Name(LeadKind kind) => kind == LeadKind.Company ? "company" : "person";

    public static string Name(LeadStatus status) => status.ToString().ToLowerInvariant();

    public static LeadKind Kind(string? word) => (word ?? "").Trim().ToLowerInvariant() switch
    {
        "person" or "" => LeadKind.Person,
        "company" => LeadKind.Company,
        _ => throw new DomainException("A lead is a person or a company.")
    };

    public static LeadStatus Status(string? word) => (word ?? "").Trim().ToLowerInvariant() switch
    {
        "new" => LeadStatus.New,
        "contacted" => LeadStatus.Contacted,
        "qualified" => LeadStatus.Qualified,
        "disqualified" => LeadStatus.Disqualified,
        _ => throw new DomainException("A status is new, contacted, qualified or disqualified.")
    };

    /// <summary>What people read and say: L-000042.</summary>
    public static string Number(int id) => $"L-{id:000000}";
}

public sealed record ContactDto(string Name, string? Title, string? Phone, string? Email, bool IsPrimary);

public sealed record ContactInput(string? Name, string? Title, string? Phone, string? Email, bool IsPrimary);

public sealed record LeadInput(string? Kind, string? Name, string? OrganizationName, string? Source, string? Phone, string? Email, string? Owner, string? Notes, IReadOnlyList<ContactInput>? Contacts)
{
    internal LeadDetails ToDetails(string? defaultOwner) => new(LeadWords.Kind(Kind), Name, OrganizationName, Source, Phone, Email, string.IsNullOrWhiteSpace(Owner) ? defaultOwner : Owner, Notes,
        [.. (Contacts ?? []).Select(c => new ContactDetails(c.Name, c.Title, c.Phone, c.Email, c.IsPrimary))]);
}

public sealed record LeadSummaryDto(
    int Id, string Number, string CompanyCode, string Kind, string Name, string? OrganizationName, string? Source, string? Phone, string? Email, string? Owner, string Status, DateTimeOffset CreatedAt)
{
    public static LeadSummaryDto Of(Lead l) => new(l.Id, LeadWords.Number(l.Id), l.CompanyCode, LeadWords.Name(l.Kind), l.Name, l.OrganizationName, l.Source, l.Phone, l.Email, l.Owner,
        LeadWords.Name(l.Status), l.CreatedAt);
}

public sealed record LeadDto(
    int Id, string Number, string CompanyCode, string Kind, string Name, string? OrganizationName, string? Source, string? Phone, string? Email, string? Owner, string? Notes, string Status,
    string? DisqualifiedReason, string? CustomerNumber, DateTimeOffset CreatedAt, DateTimeOffset StatusChangedAt, IReadOnlyList<ContactDto> Contacts, int Version)
{
    public static LeadDto Of(Lead l) => new(l.Id, LeadWords.Number(l.Id), l.CompanyCode, LeadWords.Name(l.Kind), l.Name, l.OrganizationName, l.Source, l.Phone, l.Email, l.Owner, l.Notes,
        LeadWords.Name(l.Status), l.DisqualifiedReason, l.CustomerNumber, l.CreatedAt, l.StatusChangedAt, [.. l.Contacts.Select(c => new ContactDto(c.Name, c.Title, c.Phone, c.Email, c.IsPrimary))], l.Version);
}

public sealed record PagedLeadsDto(IReadOnlyList<LeadSummaryDto> Items, int Total);

public sealed record ListLeadsQuery(string Company, string? Status, string? Owner, string? Search, int Skip, int Take) : IQuery<Result<PagedLeadsDto>>;

public sealed class ListLeadsHandler(IReadRepository<Lead> leads, CompanyDirectory companies, Microsoft.Extensions.Options.IOptions<CrmOptions> options, IAccessScopes access) : IQueryHandler<ListLeadsQuery, Result<PagedLeadsDto>>
{
    public async ValueTask<Result<PagedLeadsDto>> Handle(ListLeadsQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, PagedLeadsDto>();
        var status = string.IsNullOrWhiteSpace(query.Status) ? (LeadStatus?)null : LeadWords.Status(query.Status);
        var max = Math.Max(1, options.Value.MaxPageSize);
        var take = query.Take <= 0 ? Math.Min(50, max) : Math.Min(query.Take, max);
        var skip = Math.Max(0, query.Skip);
        // "me" is the caller: the leads they own.
        var owner = string.Equals(query.Owner?.Trim(), "me", StringComparison.OrdinalIgnoreCase) ? access.UserId ?? "-" : query.Owner;
        var total = await leads.CountAsync(new LeadsFilterSpec(company.Value.Code, status, owner, query.Search), ct);
        var page = await leads.ListAsync(new LeadsFilterSpec(company.Value.Code, status, owner, query.Search, skip, take), ct);
        return new PagedLeadsDto([.. page.Select(LeadSummaryDto.Of)], total);
    }
}

public sealed record GetLeadQuery(string Company, int Id) : IQuery<Result<LeadDto>>;

public sealed class GetLeadHandler(IReadRepository<Lead> leads) : IQueryHandler<GetLeadQuery, Result<LeadDto>>
{
    public async ValueTask<Result<LeadDto>> Handle(GetLeadQuery query, CancellationToken ct)
    {
        var lead = await leads.FirstOrDefaultAsync(new LeadByIdSpec(query.Company.Trim().ToUpperInvariant(), query.Id), ct);
        return lead is null ? Result<LeadDto>.NotFound($"There is no lead {LeadWords.Number(query.Id)} in {query.Company}.") : LeadDto.Of(lead);
    }
}

public sealed record CreateLeadCommand(string Company, LeadInput Input) : ICommand<Result<LeadDto>>;

/// <summary>Creates a lead owned by whoever is entering it, unless an owner is given.</summary>
public sealed class CreateLeadHandler(IRepository<Lead> leads, CompanyDirectory companies, IAccessScopes access, TimeProvider clock) : ICommandHandler<CreateLeadCommand, Result<LeadDto>>
{
    public async ValueTask<Result<LeadDto>> Handle(CreateLeadCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, LeadDto>();
        var lead = Lead.Create(company.Value.Code, command.Input.ToDetails(access.UserId), clock.GetUtcNow());
        await leads.AddAsync(lead, ct);
        return LeadDto.Of(lead);
    }
}

public sealed record UpdateLeadCommand(string Company, int Id, int Version, LeadInput Input) : ICommand<Result<LeadDto>>;

public sealed class UpdateLeadHandler(IRepository<Lead> leads) : ICommandHandler<UpdateLeadCommand, Result<LeadDto>>
{
    public async ValueTask<Result<LeadDto>> Handle(UpdateLeadCommand command, CancellationToken ct)
    {
        var lead = await leads.FirstOrDefaultAsync(new LeadByIdSpec(command.Company.Trim().ToUpperInvariant(), command.Id), ct);
        if (lead is null) return Result<LeadDto>.NotFound($"There is no lead {LeadWords.Number(command.Id)} in {command.Company}.");
        if (lead.Version != command.Version) return Result<LeadDto>.Conflict(Stale.Message($"The lead {LeadWords.Number(lead.Id)}"));
        lead.Update(command.Input.ToDetails(lead.Owner));
        await leads.UpdateAsync(lead, ct);
        return LeadDto.Of(lead);
    }
}

public sealed record ChangeLeadStatusCommand(string Company, int Id, int Version, string Status, string? Reason) : ICommand<Result<LeadDto>>;

public sealed class ChangeLeadStatusHandler(IRepository<Lead> leads, TimeProvider clock) : ICommandHandler<ChangeLeadStatusCommand, Result<LeadDto>>
{
    public async ValueTask<Result<LeadDto>> Handle(ChangeLeadStatusCommand command, CancellationToken ct)
    {
        var lead = await leads.FirstOrDefaultAsync(new LeadByIdSpec(command.Company.Trim().ToUpperInvariant(), command.Id), ct);
        if (lead is null) return Result<LeadDto>.NotFound($"There is no lead {LeadWords.Number(command.Id)} in {command.Company}.");
        if (lead.Version != command.Version) return Result<LeadDto>.Conflict(Stale.Message($"The lead {LeadWords.Number(lead.Id)}"));
        lead.ChangeStatus(LeadWords.Status(command.Status), command.Reason, clock.GetUtcNow());
        await leads.UpdateAsync(lead, ct);
        return LeadDto.Of(lead);
    }
}
