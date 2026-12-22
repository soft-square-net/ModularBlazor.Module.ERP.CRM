namespace ModularBlazor.Module.ERP.CRM.Core.ActivityAggregate;

public enum ActivityKind
{
    Call = 0,
    Meeting = 1,
    Task = 2,

    /// <summary>Something that was said or done, written down. It has no due date and is always done.</summary>
    Note = 3
}

/// <summary>What is typed on the activity form. Exactly one of <c>LeadId</c> and <c>OpportunityId</c> says what it is about.</summary>
public sealed record ActivityDetails(ActivityKind Kind, string? Subject, string? Notes, DateOnly? DueDate, int? LeadId, int? OpportunityId, string? Owner);

/// <summary>
/// Something to do or something done about a lead or an opportunity: a call, a meeting, a task, or a note. A call, meeting or task has a <b>due day</b> and is open until it is
/// marked done (it can be reopened); it is <b>overdue</b> when it is open and its day has passed. A note has no due day and is always done. What it is about cannot be changed.
/// </summary>
public sealed class Activity : AggregateRoot<int>, ITenantOwned
{
    public const int SubjectMaxLength = 200;
    public const int NotesMaxLength = 2000;
    public const int OwnerMaxLength = 100;

    private Activity() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public ActivityKind Kind { get; private set; }
    public string Subject { get; private set; } = "";
    public string? Notes { get; private set; }
    public DateOnly? DueDate { get; private set; }
    public int? LeadId { get; private set; }
    public int? OpportunityId { get; private set; }

    /// <summary>The user who is to do it.</summary>
    public string? Owner { get; private set; }

    public bool IsDone { get; private set; }
    public DateTimeOffset? DoneAt { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public int Version { get; private set; }

    /// <summary>Open and past its due day, as of <paramref name="today"/>.</summary>
    public bool IsOverdue(DateOnly today) => !IsDone && DueDate is { } due && due < today;

    public static Activity Create(string companyCode, ActivityDetails details, bool done, DateTimeOffset at)
    {
        var a = new Activity { CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength), CreatedAt = at, Kind = details.Kind };
        a.Set(details);
        if (done || details.Kind == ActivityKind.Note) (a.IsDone, a.DoneAt) = (true, at);
        return a;
    }

    /// <summary>Changes the details. The kind and what it is about stay as they were.</summary>
    public void Update(ActivityDetails details)
    {
        if (details.Kind != Kind) throw new DomainException("The kind of an activity cannot be changed.");
        if (details.LeadId != LeadId || details.OpportunityId != OpportunityId) throw new DomainException("What an activity is about cannot be changed.");
        Set(details);
        Version++;
    }

    /// <summary>Marks it done, or open again. A note is always done.</summary>
    public void SetDone(bool done, DateTimeOffset at)
    {
        if (Kind == ActivityKind.Note) throw new DomainException("A note is always done.");
        if (done == IsDone) throw new DomainException(done ? "It is already done." : "It is already open.");
        (IsDone, DoneAt) = (done, done ? at : null);
        Version++;
    }

    private void Set(ActivityDetails d)
    {
        var subject = d.Subject?.Trim() ?? "";
        if (subject.Length == 0) throw new DomainException("An activity needs a subject.");
        if (subject.Length > SubjectMaxLength) throw new DomainException($"A subject is at most {SubjectMaxLength} characters.");
        if ((d.LeadId is null) == (d.OpportunityId is null)) throw new DomainException("An activity is about a lead or an opportunity, not both and not neither.");
        if (d.Kind == ActivityKind.Note && d.DueDate is not null) throw new DomainException("A note has no due day.");
        if (d.Kind != ActivityKind.Note && d.DueDate is null) throw new DomainException("A call, meeting or task needs a due day.");
        (Subject, Notes, DueDate, LeadId, OpportunityId, Owner) =
            (subject, Rules.Text(d.Notes, NotesMaxLength, "note"), d.DueDate, d.LeadId, d.OpportunityId, Rules.Text(d.Owner, OwnerMaxLength, "owner"));
    }
}

/// <summary>
/// The activities of a company, filtered. <paramref name="state"/> is "open", "done" or "overdue" (open and past due as of <paramref name="today"/>).
/// Open ones come in due-day order, the rest newest first; <paramref name="take"/> above 0 makes a page.
/// </summary>
public sealed class ActivitiesFilterSpec : Specification<Activity>
{
    public ActivitiesFilterSpec(string company, ActivityKind? kind, string? state, string? owner, string? search, int? leadId, int? opportunityId, DateOnly today, int skip = 0, int take = 0)
    {
        Query.Where(a => a.CompanyCode == company);
        if (kind is { } k) Query.Where(a => a.Kind == k);
        switch (state)
        {
            case "open": Query.Where(a => !a.IsDone); break;
            case "done": Query.Where(a => a.IsDone); break;
            case "overdue": Query.Where(a => !a.IsDone && a.DueDate != null && a.DueDate < today); break;
        }
        if (!string.IsNullOrWhiteSpace(owner)) Query.Where(a => a.Owner == owner);
        if (leadId is { } l) Query.Where(a => a.LeadId == l);
        if (opportunityId is { } o) Query.Where(a => a.OpportunityId == o);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().ToLowerInvariant();
            Query.Where(a => a.Subject.ToLower().Contains(q));
        }
        if (take > 0)
        {
            if (state is "open" or "overdue") Query.OrderBy(a => a.DueDate).ThenBy(a => a.Id);
            else Query.OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id);
            Query.Skip(skip).Take(take);
        }
    }
}

public sealed class ActivityByIdSpec : SingleResultSpecification<Activity>
{
    public ActivityByIdSpec(string company, int id) => Query.Where(a => a.CompanyCode == company && a.Id == id);
}
