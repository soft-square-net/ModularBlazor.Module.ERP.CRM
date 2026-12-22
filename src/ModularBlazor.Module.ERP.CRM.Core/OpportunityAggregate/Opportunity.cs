using ModularBlazor.Module.ERP.CRM.Core.StageAggregate;

namespace ModularBlazor.Module.ERP.CRM.Core.OpportunityAggregate;

/// <summary>One move of an opportunity between stages, kept as it happened.</summary>
public sealed class StageMove
{
    private StageMove() { } // EF Core

    public int Id { get; private set; }
    public string? FromStage { get; private set; }
    public string ToStage { get; private set; } = "";
    public DateTimeOffset At { get; private set; }
    public string? By { get; private set; }
    public string? Note { get; private set; }

    internal static StageMove Of(string? from, string to, DateTimeOffset at, string? by, string? note) => new() { FromStage = from, ToStage = to, At = at, By = by, Note = note };
}

/// <summary>What is typed on the opportunity form. Exactly one of <c>LeadId</c> and <c>CustomerNumber</c> says who it is for.</summary>
public sealed record OpportunityDetails(string? Title, int? LeadId, string? CustomerNumber, decimal Amount, string? Currency, DateOnly? ExpectedClose, string? Owner, string? Notes);

/// <summary>
/// A deal being worked: for a lead or for an existing customer, with an expected amount and close date, in one of the company's stages. Its chance of winning is the stage's
/// at the time of the last move (kept, so a later change to the stage does not rewrite history), and the weighted amount is the amount times that chance. Moving to a lost
/// stage needs one of the company's lost reasons. Every move is kept with who made it and when.
/// </summary>
public sealed class Opportunity : AggregateRoot<int>, ITenantOwned
{
    public const int TitleMaxLength = 200;
    public const int NotesMaxLength = 2000;
    public const decimal MaxAmount = 999_999_999_999.99m;

    private readonly List<StageMove> _moves = [];

    private Opportunity() { } // EF Core

    public string TenantId { get; set; } = "";

    /// <summary>The key other modules use for this opportunity in events: it exists before the row is saved.</summary>
    public Guid Key { get; private set; }

    public string CompanyCode { get; private set; } = "";
    public string Title { get; private set; } = "";
    public int? LeadId { get; private set; }

    /// <summary>The MasterData customer number, for a deal with someone who already buys.</summary>
    public string? CustomerNumber { get; private set; }

    public decimal Amount { get; private set; }
    public string Currency { get; private set; } = "";
    public DateOnly? ExpectedClose { get; private set; }
    public string StageCode { get; private set; } = "";
    public StageKind StageKind { get; private set; }
    public decimal Probability { get; private set; }
    public string? LostReasonCode { get; private set; }
    public string? Owner { get; private set; }
    public string? Notes { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }
    public IReadOnlyList<StageMove> Moves => _moves;
    public int Version { get; private set; }

    /// <summary>The amount times the chance of winning, to two decimals.</summary>
    public decimal Weighted => Math.Round(Amount * Probability / 100m, 2, MidpointRounding.AwayFromZero);

    public static Opportunity Create(string companyCode, OpportunityDetails details, PipelineStage stage, string? by, DateTimeOffset at)
    {
        if (!stage.IsActive) throw new DomainException($"The stage {stage.Code} is not in use.");
        var o = new Opportunity { Key = Guid.NewGuid(), CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength), CreatedAt = at };
        o.Set(details);
        o.Enter(stage, null, by, at, null);
        return o;
    }

    public void Update(OpportunityDetails details)
    {
        Set(details);
        Version++;
    }

    /// <summary>
    /// Moves the deal to <paramref name="stage"/>. A lost stage needs <paramref name="lostReason"/> (an active reason's code, checked by the caller); any other stage clears it.
    /// Moving to the stage it is in is refused. A closed deal can be reopened by moving it to an open stage.
    /// </summary>
    public void MoveTo(PipelineStage stage, string? lostReason, string? note, string? by, DateTimeOffset at)
    {
        if (!stage.IsActive) throw new DomainException($"The stage {stage.Code} is not in use.");
        if (stage.Code == StageCode) throw new DomainException($"The opportunity is already in {stage.Code}.");
        Enter(stage, lostReason, by, at, Rules.Text(note, 500, "note"));
        Version++;
    }

    private void Enter(PipelineStage stage, string? lostReason, string? by, DateTimeOffset at, string? note)
    {
        string? reason = null;
        if (stage.Kind == StageKind.Lost)
            reason = string.IsNullOrWhiteSpace(lostReason) ? throw new DomainException("Say why the deal was lost.") : Rules.Code(lostReason);
        _moves.Add(StageMove.Of(_moves.Count == 0 ? null : StageCode, stage.Code, at, Rules.Text(by, 100, "user"), note));
        (StageCode, StageKind, Probability, LostReasonCode) = (stage.Code, stage.Kind, stage.Probability, reason);
        ClosedAt = stage.Kind == StageKind.Open ? null : at;
    }

    private void Set(OpportunityDetails d)
    {
        var title = d.Title?.Trim() ?? "";
        if (title.Length == 0) throw new DomainException("An opportunity needs a title.");
        if (title.Length > TitleMaxLength) throw new DomainException($"A title is at most {TitleMaxLength} characters.");
        var customer = string.IsNullOrWhiteSpace(d.CustomerNumber) ? null : d.CustomerNumber.Trim().ToUpperInvariant();
        if ((d.LeadId is null) == (customer is null)) throw new DomainException("An opportunity is for a lead or for an existing customer, not both and not neither.");
        if (customer is not null && customer.Length > 20) throw new DomainException("A customer number is at most 20 characters.");
        if (d.Amount < 0 || d.Amount > MaxAmount || decimal.Round(d.Amount, 2) != d.Amount) throw new DomainException("The amount is between 0 and 999,999,999,999.99 with at most two decimals.");
        var currency = (d.Currency ?? "").Trim().ToUpperInvariant();
        if (currency.Length != 3 || !currency.All(char.IsAsciiLetter)) throw new DomainException("A currency is three letters, for example EGP.");
        (Title, LeadId, CustomerNumber, Amount, Currency, ExpectedClose, Owner, Notes) =
            (title, d.LeadId, customer, d.Amount, currency, d.ExpectedClose, Rules.Text(d.Owner, 100, "owner"), Rules.Text(d.Notes, NotesMaxLength, "note"));
    }
}

/// <summary>The opportunities of a company, filtered; <paramref name="take"/> above 0 makes a page.</summary>
public sealed class OpportunitiesFilterSpec : Specification<Opportunity>
{
    public OpportunitiesFilterSpec(string company, string? stage, StageKind? kind, string? owner, string? search, int? leadId = null, int skip = 0, int take = 0)
    {
        Query.Where(o => o.CompanyCode == company);
        if (!string.IsNullOrWhiteSpace(stage)) Query.Where(o => o.StageCode == stage);
        if (kind is { } k) Query.Where(o => o.StageKind == k);
        if (!string.IsNullOrWhiteSpace(owner)) Query.Where(o => o.Owner == owner);
        if (leadId is { } l) Query.Where(o => o.LeadId == l);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().ToLowerInvariant();
            Query.Where(o => o.Title.ToLower().Contains(q) || (o.CustomerNumber != null && o.CustomerNumber.ToLower().Contains(q)));
        }
        if (take > 0) Query.OrderByDescending(o => o.CreatedAt).ThenByDescending(o => o.Id).Skip(skip).Take(take);
    }
}

public sealed class OpportunityByIdSpec : SingleResultSpecification<Opportunity>
{
    public OpportunityByIdSpec(string company, int id) => Query.Where(o => o.CompanyCode == company && o.Id == id).Include(o => o.Moves);
}
