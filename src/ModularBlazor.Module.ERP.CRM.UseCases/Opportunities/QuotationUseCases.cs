using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.CRM.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.CRM.Core.LeadAggregate;
using ModularBlazor.Module.ERP.CRM.Core.OpportunityAggregate;
using ModularBlazor.Module.ERP.CRM.Core.StageAggregate;
using ModularBlazor.Module.ERP.CRM.UseCases.Companies;
using ModularBlazor.Module.ERP.CRM.UseCases.Leads;
using ModularBlazor.Module.ERP.CRM.UseCases.Setup;

namespace ModularBlazor.Module.ERP.CRM.UseCases.Opportunities;

/// <summary>
/// <c>erp-crm.quotation-requested.v1</c>: a deal asks Sales for a draft quotation of one item at the agreed unit price. <c>Key</c> is the opportunity's identity; Sales keeps it in the
/// quotation's reference, so asking twice makes one quotation. The customer exists in MasterData by now.
/// </summary>
public sealed record QuotationRequested(
    Guid Key, string CompanyCode, string OpportunityNumber, string Title, string Customer, string Item, decimal Quantity, decimal UnitPrice, DateOnly ValidUntil, string? RequestedBy);

/// <summary>This module's copy of <c>erp-sales.quotation-answered.v1</c>.</summary>
public sealed record QuotationAnswered(Guid Key, string CompanyCode, bool Accepted, string? Reason);

/// <summary>This module's copy of <c>erp-sales.quotation-order-approved.v1</c>.</summary>
public sealed record QuotationOrderApproved(Guid Key, string CompanyCode, int QuotationId, string? QuotationNumber, string? OrderNumber);

/// <summary>What is typed in the "Create quotation" form. <c>Customer</c> and <c>Country</c> matter only for a deal from a lead that is not a customer yet.</summary>
public sealed record QuotationRequestInput(string? Item, decimal Quantity, int ValidDays, string? Customer, string? Country);

public sealed record RequestQuotationCommand(string Company, int Id, int Version, QuotationRequestInput Input) : ICommand<Result<OpportunityDto>>;

/// <summary>
/// Asks Sales for a draft quotation for an open deal. A deal from a lead first makes the lead a MasterData customer (the code is typed, the name and contacts are the lead's; a lead
/// that already became a customer reuses it); a deal for an existing customer checks the customer is there and active. The amount must be the unit price times the quantity to the cent,
/// and the currency the company's (Sales quotes in it). The answer comes later, as an event.
/// </summary>
public sealed class RequestQuotationHandler(
    IRepository<Opportunity> opportunities, IRepository<Lead> leads, CompanyDirectory companies, ICustomerService customers, IAccessScopes access, IIntegrationEvents events, TimeProvider clock)
    : ICommandHandler<RequestQuotationCommand, Result<OpportunityDto>>
{
    public async ValueTask<Result<OpportunityDto>> Handle(RequestQuotationCommand command, CancellationToken ct)
    {
        var code = command.Company.Trim().ToUpperInvariant();
        var o = await opportunities.FirstOrDefaultAsync(new OpportunityByIdSpec(code, command.Id), ct);
        if (o is null) return Result<OpportunityDto>.NotFound($"There is no opportunity {OpportunityWords.Number(command.Id)} in {command.Company}.");
        if (o.Version != command.Version) return Result<OpportunityDto>.Conflict(Stale.Message($"The opportunity {OpportunityWords.Number(o.Id)}"));
        var company = await companies.FindAsync(code, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, OpportunityDto>();

        var input = command.Input;
        var item = (input.Item ?? "").Trim().ToUpperInvariant();
        if (item.Length == 0 || item.Length > 20) return Invalid("item", "Say which item to quote (its code in MasterData).");
        if (input.Quantity <= 0 || input.Quantity > 1_000_000 || decimal.Round(input.Quantity, 4) != input.Quantity) return Invalid("quantity", "The quantity is more than 0, with at most four decimals.");
        if (input.ValidDays is < 1 or > 365) return Invalid("validDays", "A quotation is valid for 1 to 365 days.");
        if (!string.Equals(o.Currency, company.Value.BaseCurrency, StringComparison.OrdinalIgnoreCase))
            return Invalid("currency", $"Sales quotes in the company's currency ({company.Value.BaseCurrency}); this deal is in {o.Currency}. Change its currency first.");
        if (o.Amount <= 0) return Invalid("amount", "Give the deal an amount before asking for a quotation.");
        var unitPrice = decimal.Round(o.Amount / input.Quantity, 2, MidpointRounding.AwayFromZero);
        if (decimal.Round(unitPrice * input.Quantity, 2, MidpointRounding.AwayFromZero) != o.Amount)
            return Invalid("quantity", $"{o.Amount:0.00} does not divide into whole cents over {input.Quantity}; change the quantity or the amount.");
        if (o.StageKind != StageKind.Open) return Result<OpportunityDto>.Conflict("A quotation is asked for on a deal that is still open.");
        if (o.QuotationState is QuotationState.Requested or QuotationState.Created or QuotationState.OrderApproved)
            return Result<OpportunityDto>.Conflict(o.QuotationState == QuotationState.Requested ? "A quotation was already asked for; wait for Sales to answer." : "A quotation was already made for this deal.");

        try
        {
            var customer = await ResolveCustomerAsync(o, code, input, ct);
            if (!customer.IsSuccess) return customer.As<string, OpportunityDto>();

            var at = clock.GetUtcNow();
            o.RequestQuotation(customer.Value, at);
            events.Publish(CrmEvents.QuotationRequested,
                new QuotationRequested(o.Key, o.CompanyCode, OpportunityWords.Number(o.Id), o.Title, customer.Value, item, input.Quantity, unitPrice,
                    DateOnly.FromDateTime(at.UtcDateTime).AddDays(input.ValidDays), access.UserId),
                $"opportunity:{o.Key}");
            OpportunityEvents.Publish(events, o);
            await opportunities.UpdateAsync(o, ct); // the events are written by this save, so they are published before it
            return OpportunityDto.Of(o);
        }
        catch (MasterDataRefusedException e)
        {
            return Result<OpportunityDto>.Invalid(new ValidationError("customer", e.Message));
        }
        catch (MasterDataUnavailableException e)
        {
            return Result<OpportunityDto>.Unavailable(e.Message);
        }
    }

    private async Task<Result<string>> ResolveCustomerAsync(Opportunity o, string company, QuotationRequestInput input, CancellationToken ct)
    {
        if (o.CustomerNumber is { } existing)
        {
            var found = await customers.FindAsync(existing, ct);
            if (found is null) return Result<string>.Invalid(new ValidationError("customer", $"There is no customer {existing} in MasterData."));
            if (!found.IsCustomer || !found.IsActive) return Result<string>.Invalid(new ValidationError("customer", $"{existing} is not an active customer."));
            return found.Code;
        }

        var lead = await leads.FirstOrDefaultAsync(new LeadByIdSpec(company, o.LeadId!.Value), ct);
        if (lead is null) return Result<string>.Invalid(new ValidationError("leadId", $"There is no lead {LeadWords.Number(o.LeadId.Value)} in {company}."));
        if (lead.CustomerNumber is { } made) return made;

        var customerCode = (input.Customer ?? "").Trim().ToUpperInvariant();
        if (customerCode.Length == 0) return Result<string>.Invalid(new ValidationError("customer", "Give the code of the new customer."));
        var country = (input.Country ?? "").Trim().ToUpperInvariant();
        if (country.Length != 2) return Result<string>.Invalid(new ValidationError("country", "Give the customer's country as its two-letter code, for example EG."));
        var primary = lead.Contacts.FirstOrDefault(c => c.IsPrimary);
        var created = await customers.CreateAsync(new NewCustomer(customerCode, lead.Name, lead.Name, country, primary?.Email ?? lead.Email, primary?.Phone ?? lead.Phone), ct);
        lead.SetCustomer(created.Code);
        await leads.UpdateAsync(lead, ct);
        return created.Code;
    }

    private static Result<OpportunityDto> Invalid(string field, string message) => Result<OpportunityDto>.Invalid(new ValidationError(field, message));
}

/// <summary>Sales' answer: the draft was made, or why not. The platform saves with the inbox row, so it never saves. One that arrives twice, or for nothing asked, changes nothing.</summary>
public sealed class QuotationAnsweredHandler(IRepository<Opportunity> opportunities, IIntegrationEvents events) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var answer = envelope.DataAs<QuotationAnswered>();
        if (await opportunities.FirstOrDefaultAsync(new OpportunityByKeySpec(answer.CompanyCode.Trim().ToUpperInvariant(), answer.Key), ct) is not { } o) return;
        if (!o.QuotationAnswered(answer.Accepted, answer.Reason)) return;
        OpportunityEvents.Publish(events, o);
    }
}

/// <summary>The order made from the quotation was approved in Sales: the deal moves to the company's first active won stage (when it has one).</summary>
public sealed class QuotationOrderApprovedHandler(IRepository<Opportunity> opportunities, IReadRepository<PipelineStage> stages, IIntegrationEvents events, TimeProvider clock) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var approved = envelope.DataAs<QuotationOrderApproved>();
        var code = approved.CompanyCode.Trim().ToUpperInvariant();
        if (await opportunities.FirstOrDefaultAsync(new OpportunityByKeySpec(code, approved.Key), ct) is not { } o) return;
        var changed = o.QuotationOrderApproved(approved.QuotationNumber);
        if (o.StageKind != StageKind.Won && (await stages.ListAsync(new StagesOfCompanySpec(code), ct)).FirstOrDefault(s => s.IsActive && s.Kind == StageKind.Won) is { } won)
        {
            o.MoveTo(won, null, $"The order {approved.OrderNumber} was approved in Sales", "sales", clock.GetUtcNow());
            changed = true;
        }
        if (changed) OpportunityEvents.Publish(events, o);
    }
}
