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

/// <summary>Where the quotation CRM asked Sales for has got to.</summary>
public enum QuotationState
{
    None = 0,

    /// <summary>Asked for; Sales has not answered yet.</summary>
    Requested = 1,

    /// <summary>Sales made the draft quotation.</summary>
    Created = 2,

    /// <summary>Sales could not make it; the reason is kept and it can be asked for again.</summary>
    Rejected = 3,

    /// <summary>The order made from the quotation was approved in Sales: the deal is won.</summary>
    OrderApproved = 4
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

    /// <summary>The MasterData customer the quotation is for (the deal's customer, or the one made from its lead).</summary>
    public string? QuotationCustomer { get; private set; }

    public QuotationState QuotationState { get; private set; }

    /// <summary>Why Sales could not make the quotation.</summary>
    public string? QuotationMessage { get; private set; }

    /// <summary>The quotation's number in Sales, known once its order is approved.</summary>
    public string? QuotationNumber { get; private set; }

    public DateTimeOffset? QuotationRequestedAt { get; private set; }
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

    /// <summary>
    /// Asks for a quotation for <paramref name="customer"/>. Only an open deal that has none under way (or whose last request was rejected) can ask.
    /// </summary>
    public void RequestQuotation(string customer, DateTimeOffset at)
    {
        if (StageKind != StageKind.Open) throw new DomainException("A quotation is asked for on a deal that is still open.");
        if (QuotationState is QuotationState.Requested or QuotationState.Created or QuotationState.OrderApproved)
            throw new DomainException(QuotationState == QuotationState.Requested ? "A quotation was already asked for; wait for Sales to answer." : "A quotation was already made for this deal.");
        (QuotationCustomer, QuotationState, QuotationMessage, QuotationNumber, QuotationRequestedAt) = (Rules.Code(customer, 20), QuotationState.Requested, null, null, at);
        Version++;
    }

    /// <summary>Sales' answer to the request. Ignored (false) when nothing is waiting for one, so an answer that arrives twice changes nothing.</summary>
    public bool QuotationAnswered(bool accepted, string? reason)
    {
        if (QuotationState != QuotationState.Requested) return false;
        (QuotationState, QuotationMessage) = (accepted ? QuotationState.Created : QuotationState.Rejected, accepted ? null : Rules.Text(reason, 500, "reason") ?? "Sales could not make the quotation.");
        Version++;
        return true;
    }

    /// <summary>The order made from the quotation was approved. False when it was already known or no quotation was asked for.</summary>
    public bool QuotationOrderApproved(string? quotationNumber)
    {
        if (QuotationState is QuotationState.None or QuotationState.OrderApproved) return false;
        (QuotationState, QuotationMessage, QuotationNumber) = (QuotationState.OrderApproved, null, Rules.Text(quotationNumber, 50, "number"));
        Version++;
        return true;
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

/// <summary>A company's opportunities in the order they were made, in pages, without tracking (for a replay of <c>erp-crm.opportunity-changed.v1</c>).</summary>
public sealed class OpportunitiesOfCompanyPageSpec : Specification<Opportunity>
{
    public OpportunitiesOfCompanyPageSpec(string company, int skip, int take) =>
        Query.Where(o => o.CompanyCode == company).OrderBy(o => o.Id).Skip(skip).Take(take).AsNoTracking();
}

/// <summary>The opportunity whose identity other modules know (its <c>Key</c>).</summary>
public sealed class OpportunityByKeySpec : SingleResultSpecification<Opportunity>
{
    public OpportunityByKeySpec(string company, Guid key) => Query.Where(o => o.CompanyCode == company && o.Key == key).Include(o => o.Moves);
}

public sealed class OpportunityByIdSpec : SingleResultSpecification<Opportunity>
{
    public OpportunityByIdSpec(string company, int id) => Query.Where(o => o.CompanyCode == company && o.Id == id).Include(o => o.Moves);
}
