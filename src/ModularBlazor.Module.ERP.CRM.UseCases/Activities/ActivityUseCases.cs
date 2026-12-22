using ModularBlazor.Module.ERP.CRM.Core.ActivityAggregate;
using ModularBlazor.Module.ERP.CRM.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.CRM.Core.LeadAggregate;
using ModularBlazor.Module.ERP.CRM.Core.OpportunityAggregate;
using ModularBlazor.Module.ERP.CRM.UseCases.Companies;
using ModularBlazor.Module.ERP.CRM.UseCases.Leads;
using ModularBlazor.Module.ERP.CRM.UseCases.Opportunities;

namespace ModularBlazor.Module.ERP.CRM.UseCases.Activities;

/// <summary>The words the API uses for an activity's kind and state.</summary>
public static class ActivityWords
{
    public static string Name(ActivityKind kind) => kind.ToString().ToLowerInvariant();

    public static ActivityKind Kind(string? word) => (word ?? "").Trim().ToLowerInvariant() switch
    {
        "call" => ActivityKind.Call,
        "meeting" => ActivityKind.Meeting,
        "task" => ActivityKind.Task,
        "note" => ActivityKind.Note,
        _ => throw new DomainException("An activity is a call, meeting, task or note.")
    };

    public static string? State(string? word) => (word ?? "").Trim().ToLowerInvariant() switch
    {
        "" => null,
        "open" => "open",
        "done" => "done",
        "overdue" => "overdue",
        _ => throw new DomainException("A state is open, done or overdue.")
    };

    /// <summary>What people read and say: A-000042.</summary>
    public static string Number(int id) => $"A-{id:000000}";

    public static DateOnly Today(TimeProvider clock) => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
}

public sealed record ActivityInput(string? Kind, string? Subject, string? Notes, DateOnly? DueDate, int? LeadId, int? OpportunityId, string? Owner, bool Done)
{
    internal ActivityDetails ToDetails(string? defaultOwner) =>
        new(ActivityWords.Kind(Kind), Subject, Notes, DueDate, LeadId, OpportunityId, string.IsNullOrWhiteSpace(Owner) ? defaultOwner : Owner);
}

public sealed record ActivityDto(
    int Id, string Number, string CompanyCode, string Kind, string Subject, string? Notes, DateOnly? DueDate, int? LeadId, int? OpportunityId, string About, string? Owner, bool IsDone, bool IsOverdue,
    DateTimeOffset? DoneAt, DateTimeOffset CreatedAt, int Version)
{
    /// <summary><c>About</c> reads like "L-000007" or "O-000003".</summary>
    public static ActivityDto Of(Activity a, DateOnly today) =>
        new(a.Id, ActivityWords.Number(a.Id), a.CompanyCode, ActivityWords.Name(a.Kind), a.Subject, a.Notes, a.DueDate, a.LeadId, a.OpportunityId,
            a.LeadId is { } l ? LeadWords.Number(l) : OpportunityWords.Number(a.OpportunityId!.Value), a.Owner, a.IsDone, a.IsOverdue(today), a.DoneAt, a.CreatedAt, a.Version);
}

/// <summary>One page of activities and, beside it, how many are overdue for the same owner and subject (ignoring kind, state and search).</summary>
public sealed record PagedActivitiesDto(IReadOnlyList<ActivityDto> Items, int Total, int Overdue);

public sealed record ListActivitiesQuery(string Company, string? Kind, string? State, string? Owner, string? Search, int? LeadId, int? OpportunityId, int Skip, int Take) : IQuery<Result<PagedActivitiesDto>>;

public sealed class ListActivitiesHandler(IReadRepository<Activity> activities, CompanyDirectory companies, Microsoft.Extensions.Options.IOptions<CrmOptions> options, IAccessScopes access, TimeProvider clock)
    : IQueryHandler<ListActivitiesQuery, Result<PagedActivitiesDto>>
{
    public async ValueTask<Result<PagedActivitiesDto>> Handle(ListActivitiesQuery query, CancellationToken ct)
    {
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, PagedActivitiesDto>();
        var code = company.Value.Code;
        var kind = string.IsNullOrWhiteSpace(query.Kind) ? (ActivityKind?)null : ActivityWords.Kind(query.Kind);
        var state = ActivityWords.State(query.State);
        var owner = string.Equals(query.Owner?.Trim(), "me", StringComparison.OrdinalIgnoreCase) ? access.UserId ?? "-" : query.Owner;
        var today = ActivityWords.Today(clock);
        var max = Math.Max(1, options.Value.MaxPageSize);
        var take = query.Take <= 0 ? Math.Min(50, max) : Math.Min(query.Take, max);
        var skip = Math.Max(0, query.Skip);
        var total = await activities.CountAsync(new ActivitiesFilterSpec(code, kind, state, owner, query.Search, query.LeadId, query.OpportunityId, today), ct);
        var overdue = await activities.CountAsync(new ActivitiesFilterSpec(code, null, "overdue", owner, null, query.LeadId, query.OpportunityId, today), ct);
        var page = await activities.ListAsync(new ActivitiesFilterSpec(code, kind, state, owner, query.Search, query.LeadId, query.OpportunityId, today, skip, take), ct);
        return new PagedActivitiesDto([.. page.Select(a => ActivityDto.Of(a, today))], total, overdue);
    }
}

public sealed record GetActivityQuery(string Company, int Id) : IQuery<Result<ActivityDto>>;

public sealed class GetActivityHandler(IReadRepository<Activity> activities, TimeProvider clock) : IQueryHandler<GetActivityQuery, Result<ActivityDto>>
{
    public async ValueTask<Result<ActivityDto>> Handle(GetActivityQuery query, CancellationToken ct)
    {
        var a = await activities.FirstOrDefaultAsync(new ActivityByIdSpec(query.Company.Trim().ToUpperInvariant(), query.Id), ct);
        return a is null ? Result<ActivityDto>.NotFound($"There is no activity {ActivityWords.Number(query.Id)} in {query.Company}.") : ActivityDto.Of(a, ActivityWords.Today(clock));
    }
}

public sealed record CreateActivityCommand(string Company, ActivityInput Input) : ICommand<Result<ActivityDto>>;

/// <summary>Creates an activity for the lead or opportunity it is about (which must exist in the company), assigned to whoever enters it unless an owner is given.</summary>
public sealed class CreateActivityHandler(
    IRepository<Activity> activities, IReadRepository<Lead> leads, IReadRepository<Opportunity> opportunities, CompanyDirectory companies, IAccessScopes access, TimeProvider clock)
    : ICommandHandler<CreateActivityCommand, Result<ActivityDto>>
{
    public async ValueTask<Result<ActivityDto>> Handle(CreateActivityCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, ActivityDto>();
        var code = company.Value.Code;
        var input = command.Input;
        if (input.LeadId is { } leadId && await leads.FirstOrDefaultAsync(new LeadByIdSpec(code, leadId), ct) is null)
            return Result<ActivityDto>.Invalid(new ValidationError("leadId", $"There is no lead {LeadWords.Number(leadId)} in {code}."));
        if (input.OpportunityId is { } oppId && await opportunities.FirstOrDefaultAsync(new OpportunityByIdSpec(code, oppId), ct) is null)
            return Result<ActivityDto>.Invalid(new ValidationError("opportunityId", $"There is no opportunity {OpportunityWords.Number(oppId)} in {code}."));
        var a = Activity.Create(code, input.ToDetails(access.UserId), input.Done, clock.GetUtcNow());
        await activities.AddAsync(a, ct);
        return ActivityDto.Of(a, ActivityWords.Today(clock));
    }
}

public sealed record UpdateActivityCommand(string Company, int Id, int Version, ActivityInput Input) : ICommand<Result<ActivityDto>>;

public sealed class UpdateActivityHandler(IRepository<Activity> activities, TimeProvider clock) : ICommandHandler<UpdateActivityCommand, Result<ActivityDto>>
{
    public async ValueTask<Result<ActivityDto>> Handle(UpdateActivityCommand command, CancellationToken ct)
    {
        var a = await activities.FirstOrDefaultAsync(new ActivityByIdSpec(command.Company.Trim().ToUpperInvariant(), command.Id), ct);
        if (a is null) return Result<ActivityDto>.NotFound($"There is no activity {ActivityWords.Number(command.Id)} in {command.Company}.");
        if (a.Version != command.Version) return Result<ActivityDto>.Conflict(Stale.Message($"The activity {ActivityWords.Number(a.Id)}"));
        a.Update(command.Input.ToDetails(a.Owner));
        await activities.UpdateAsync(a, ct);
        return ActivityDto.Of(a, ActivityWords.Today(clock));
    }
}

public sealed record SetActivityDoneCommand(string Company, int Id, int Version, bool Done) : ICommand<Result<ActivityDto>>;

public sealed class SetActivityDoneHandler(IRepository<Activity> activities, TimeProvider clock) : ICommandHandler<SetActivityDoneCommand, Result<ActivityDto>>
{
    public async ValueTask<Result<ActivityDto>> Handle(SetActivityDoneCommand command, CancellationToken ct)
    {
        var a = await activities.FirstOrDefaultAsync(new ActivityByIdSpec(command.Company.Trim().ToUpperInvariant(), command.Id), ct);
        if (a is null) return Result<ActivityDto>.NotFound($"There is no activity {ActivityWords.Number(command.Id)} in {command.Company}.");
        if (a.Version != command.Version) return Result<ActivityDto>.Conflict(Stale.Message($"The activity {ActivityWords.Number(a.Id)}"));
        a.SetDone(command.Done, clock.GetUtcNow());
        await activities.UpdateAsync(a, ct);
        return ActivityDto.Of(a, ActivityWords.Today(clock));
    }
}
