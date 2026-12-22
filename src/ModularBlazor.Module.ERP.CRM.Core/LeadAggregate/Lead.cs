namespace ModularBlazor.Module.ERP.CRM.Core.LeadAggregate;

public enum LeadKind
{
    Person = 0,
    Company = 1
}

public enum LeadStatus
{
    /// <summary>Just entered; nobody has been in touch.</summary>
    New = 0,

    /// <summary>Someone has been in touch.</summary>
    Contacted = 1,

    /// <summary>Worth an opportunity (C3).</summary>
    Qualified = 2,

    /// <summary>Not worth following; a reason is kept. It can be reopened.</summary>
    Disqualified = 3
}

/// <summary>A person to reach at the lead.</summary>
public sealed record ContactDetails(string? Name, string? Title, string? Phone, string? Email, bool IsPrimary);

/// <summary>What is typed on the lead form. <c>Source</c> is one of <see cref="Lead.Sources"/>.</summary>
public sealed record LeadDetails(
    LeadKind Kind, string? Name, string? OrganizationName, string? Source, string? Phone, string? Email, string? Owner, string? Notes, IReadOnlyList<ContactDetails> Contacts);

public sealed class LeadContact
{
    private LeadContact() { } // EF Core

    public int Id { get; private set; }
    public string Name { get; private set; } = "";
    public string? Title { get; private set; }
    public string? Phone { get; private set; }
    public string? Email { get; private set; }
    public bool IsPrimary { get; private set; }

    internal static LeadContact Of(ContactDetails d)
    {
        var name = d.Name?.Trim() ?? "";
        if (name.Length == 0) throw new DomainException("A contact needs a name.");
        if (name.Length > Rules.NameMaxLength) throw new DomainException($"A name is at most {Rules.NameMaxLength} characters.");
        return new LeadContact { Name = name, Title = Rules.Text(d.Title, 100, "title"), Phone = Rules.Phone(d.Phone), Email = Rules.Email(d.Email), IsPrimary = d.IsPrimary };
    }
}

/// <summary>
/// A prospect: a person or a company that might buy. It is a name and contacts in CRM only: no customer is made in MasterData until an opportunity is won (C5).
/// A lead moves New, Contacted, Qualified, or is Disqualified with a reason and can be reopened. Its owner is the user responsible for it.
/// </summary>
public sealed class Lead : AggregateRoot<int>, ITenantOwned
{
    public const int MaxContacts = 20;
    public const int OwnerMaxLength = 100;
    public const int NotesMaxLength = 2000;
    public const int ReasonMaxLength = 500;

    /// <summary>Where leads come from.</summary>
    public static IReadOnlyList<string> Sources { get; } = ["web", "referral", "call", "event", "social", "other"];

    private readonly List<LeadContact> _contacts = [];

    private Lead() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public LeadKind Kind { get; private set; }
    public string Name { get; private set; } = "";

    /// <summary>For a person: the organisation they are with.</summary>
    public string? OrganizationName { get; private set; }

    public string? Source { get; private set; }
    public string? Phone { get; private set; }
    public string? Email { get; private set; }
    public string? Owner { get; private set; }
    public string? Notes { get; private set; }
    public LeadStatus Status { get; private set; }
    public string? DisqualifiedReason { get; private set; }

    /// <summary>The MasterData customer made from this lead when its first quotation was asked for; later deals of the lead reuse it.</summary>
    public string? CustomerNumber { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset StatusChangedAt { get; private set; }
    public IReadOnlyList<LeadContact> Contacts => _contacts;
    public int Version { get; private set; }

    public static Lead Create(string companyCode, LeadDetails details, DateTimeOffset at)
    {
        var lead = new Lead { CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength), Status = LeadStatus.New, CreatedAt = at, StatusChangedAt = at };
        lead.Set(details);
        return lead;
    }

    public void Update(LeadDetails details)
    {
        Set(details);
        Version++;
    }

    /// <summary>Moves the lead. New to Contacted or Qualified; Contacted to Qualified; Qualified back to Contacted; any of them to Disqualified (with a reason); Disqualified only back to New.</summary>
    public void ChangeStatus(LeadStatus to, string? reason, DateTimeOffset at)
    {
        var allowed = (Status, to) switch
        {
            (LeadStatus.New, LeadStatus.Contacted or LeadStatus.Qualified or LeadStatus.Disqualified) => true,
            (LeadStatus.Contacted, LeadStatus.Qualified or LeadStatus.Disqualified) => true,
            (LeadStatus.Qualified, LeadStatus.Contacted or LeadStatus.Disqualified) => true,
            (LeadStatus.Disqualified, LeadStatus.New) => true,
            _ => false
        };
        if (!allowed) throw new DomainException($"A {Status.ToString().ToLowerInvariant()} lead cannot become {to.ToString().ToLowerInvariant()}.");
        if (to == LeadStatus.Disqualified)
            DisqualifiedReason = Rules.Text(reason, ReasonMaxLength, "reason") ?? throw new DomainException("Say why the lead is disqualified.");
        else
            DisqualifiedReason = null;
        Status = to;
        StatusChangedAt = at;
        Version++;
    }

    /// <summary>Records the customer made from this lead (once; it is never changed).</summary>
    public void SetCustomer(string customerNumber)
    {
        var number = Rules.Code(customerNumber, 20);
        if (CustomerNumber is not null && CustomerNumber != number) throw new DomainException($"This lead is already the customer {CustomerNumber}.");
        if (CustomerNumber == number) return;
        CustomerNumber = number;
        Version++;
    }

    private void Set(LeadDetails d)
    {
        var name = d.Name?.Trim() ?? "";
        if (name.Length == 0) throw new DomainException("A lead needs a name.");
        if (name.Length > Rules.NameMaxLength) throw new DomainException($"A name is at most {Rules.NameMaxLength} characters.");
        var source = string.IsNullOrWhiteSpace(d.Source) ? null : d.Source.Trim().ToLowerInvariant();
        if (source is not null && !Sources.Contains(source)) throw new DomainException($"A source is one of: {string.Join(", ", Sources)}.");
        if (d.Contacts.Count > MaxContacts) throw new DomainException($"A lead has at most {MaxContacts} contacts.");
        var contacts = d.Contacts.Select(LeadContact.Of).ToList();
        if (contacts.Count(c => c.IsPrimary) > 1) throw new DomainException("Only one contact is the main one.");
        (Kind, Name, OrganizationName, Source, Phone, Email, Owner, Notes) =
            (d.Kind, name, Rules.Text(d.OrganizationName, Rules.NameMaxLength, "name"), source, Rules.Phone(d.Phone), Rules.Email(d.Email),
             Rules.Text(d.Owner, OwnerMaxLength, "owner"), Rules.Text(d.Notes, NotesMaxLength, "note"));
        _contacts.Clear();
        _contacts.AddRange(contacts);
    }
}

/// <summary>The leads of a company, filtered; <paramref name="skip"/> and <paramref name="take"/> make a page (take 0: no paging, for counting).</summary>
public sealed class LeadsFilterSpec : Specification<Lead>
{
    public LeadsFilterSpec(string company, LeadStatus? status, string? owner, string? search, int skip = 0, int take = 0)
    {
        Query.Where(l => l.CompanyCode == company);
        if (status is { } s) Query.Where(l => l.Status == s);
        if (!string.IsNullOrWhiteSpace(owner)) Query.Where(l => l.Owner == owner);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().ToLowerInvariant();
            Query.Where(l => l.Name.ToLower().Contains(q) || (l.OrganizationName != null && l.OrganizationName.ToLower().Contains(q))
                || (l.Email != null && l.Email.ToLower().Contains(q)) || (l.Phone != null && l.Phone.Contains(q)));
        }
        if (take > 0) Query.OrderByDescending(l => l.CreatedAt).ThenByDescending(l => l.Id).Skip(skip).Take(take);
    }
}

public sealed class LeadByIdSpec : SingleResultSpecification<Lead>
{
    public LeadByIdSpec(string company, int id) => Query.Where(l => l.CompanyCode == company && l.Id == id).Include(l => l.Contacts);
}
