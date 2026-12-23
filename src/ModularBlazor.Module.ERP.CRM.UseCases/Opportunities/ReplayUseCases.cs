using Microsoft.Extensions.Options;
using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.CRM.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.CRM.Core.OpportunityAggregate;
using ModularBlazor.Module.ERP.CRM.UseCases.Companies;

namespace ModularBlazor.Module.ERP.CRM.UseCases.Opportunities;

/// <summary>How many events of one type a replay wrote.</summary>
public sealed record ReplayCount(string Event, int Count);

public sealed record ReplayDto(string Company, IReadOnlyList<ReplayCount> Sent);

/// <summary>
/// Sends <c>erp-crm.opportunity-changed.v1</c> again for every opportunity of a company, as it is now (any stage, open, won or lost), for a module that joined after the
/// opportunities were made (Reporting). The platform keeps sent events for seven days only, so history cannot be read back: the event is built from the stored opportunity by the
/// same code a change uses, with its current version. A module that already holds that version ignores it, so a replay is safe to run twice. Nothing changes here.
/// </summary>
public sealed record ReplayCommand(string Company) : ICommand<Result<ReplayDto>>;

public sealed class ReplayHandler(IRepository<Opportunity> opportunities, CompanyDirectory companies, IOptions<CrmOptions> options, IIntegrationEvents events)
    : ICommandHandler<ReplayCommand, Result<ReplayDto>>
{
    public async ValueTask<Result<ReplayDto>> Handle(ReplayCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, ReplayDto>();

        var size = Math.Clamp(options.Value.MaxPageSize, 1, 500);
        var sent = 0;
        for (var skip = 0; ; skip += size)
        {
            var batch = await opportunities.ListAsync(new OpportunitiesOfCompanyPageSpec(company.Value.Code, skip, size), ct);
            foreach (var opportunity in batch)
            {
                OpportunityEvents.Publish(events, opportunity);
                sent++;
            }
            await opportunities.SaveChangesAsync(ct); // publishing writes outbox rows into the context; no record changed, so this saves only those
            if (batch.Count < size) break;
        }
        return new ReplayDto(company.Value.Code, [new ReplayCount(CrmEvents.OpportunityChanged, sent)]);
    }
}
