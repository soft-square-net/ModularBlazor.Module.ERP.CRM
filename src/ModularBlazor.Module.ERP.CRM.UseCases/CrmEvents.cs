namespace ModularBlazor.Module.ERP.CRM.UseCases;

/// <summary>The events this module reads. Its own (opportunity changes, a quotation request) come with the slices that need them.</summary>
public static class CrmEvents
{
    /// <summary>MasterData's companies, to keep this module's copies.</summary>
    public const string CompanyChanged = "erp-masterdata.company-changed.v1";

    /// <summary>Published whenever an opportunity is created, changed or moved to another stage (see <see cref="Opportunities.OpportunityChanged"/>). Sales reads it from C5.</summary>
    public const string OpportunityChanged = "erp-crm.opportunity-changed.v1";

    /// <summary>Published when a deal asks Sales for a quotation (see <see cref="Opportunities.QuotationRequested"/>).</summary>
    public const string QuotationRequested = "erp-crm.quotation-requested.v1";

    /// <summary>Sales' answer to a request: the draft was made, or why not.</summary>
    public const string QuotationAnswered = "erp-sales.quotation-answered.v1";

    /// <summary>Sales says the order made from a requested quotation was approved.</summary>
    public const string QuotationOrderApproved = "erp-sales.quotation-order-approved.v1";

    /// <summary>The patterns this module handles (the manifest's <c>Subscriptions</c>).</summary>
    public static IReadOnlyList<string> Subscriptions { get; } = [CompanyChanged, QuotationAnswered, QuotationOrderApproved];
}
