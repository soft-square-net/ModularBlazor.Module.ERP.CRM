using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using soft.square.net.WebApi.Data.Messaging;
using ModularBlazor.Module.ERP.CRM.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.CRM.Core.LeadAggregate;
using ModularBlazor.Module.ERP.CRM.Core.OpportunityAggregate;
using ModularBlazor.Module.ERP.CRM.Core.StageAggregate;
using ModularBlazor.Module.ERP.CRM.Infrastructure.Data;
using ModularBlazor.Module.ERP.CRM.UseCases;
using ModularBlazor.Module.ERP.CRM.UseCases.Companies;
using ModularBlazor.Module.ERP.CRM.UseCases.Opportunities;
using ModularBlazor.Module.ERP.CRM.UseCases.Setup;

namespace ModularBlazor.Module.ERP.CRM.IntegrationTests.Data;

/// <summary>
/// With the platform's real integration events: the repositories save on add and update, and the outbox row is written by that save, so a handler must publish BEFORE it saves.
/// A handler that publishes after its save leaves the event unwritten (nothing saves again), and no other module ever hears of it. The other tests use a recording fake and cannot see this.
/// </summary>
public sealed class EventsAreWrittenTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }

    private sealed class Customers : ICustomerService
    {
        public Task<CustomerInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CustomerInfo?>(new CustomerInfo(code, "Delta", "دلتا", true, true));
        public Task<CustomerInfo> CreateAsync(NewCustomer customer, CancellationToken ct) => throw new NotSupportedException();
    }

    private sealed class Access : IAccessScopes
    {
        public string? UserId => "ann";
        public Task<bool> HasPermissionAsync(string permission, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> HasPermissionAsync(string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
        public Task<IReadOnlyList<string>> ScopesAsync(string permission, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<string>>([]);
        public Task<IReadOnlyCollection<string>> PermissionsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyCollection<string>>([]);
        public Task<bool> UserHasPermissionAsync(string userId, string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
    }

    [Fact]
    public async Task CreatingMovingAndAskingForAQuotationWriteTheirEventsToTheOutbox()
    {
        await using var context = database.For("outbox1");
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        await context.SaveChangesAsync(Ct);
        var events = new IntegrationEvents<CrmDbContext>(context, new IntegrationEventContext(), new IntegrationEventsSettings<CrmDbContext>(new IntegrationEventsOptions { Source = "erp-crm" }));
        var companies = new CompanyDirectory(new EfRepository<CompanyCopy>(context), new NoCompanies());
        await new UseDefaultsHandler(new EfRepository<PipelineStage>(context), new EfRepository<LostReason>(context), companies).Handle(new UseDefaultsCommand("hq"), Ct);
        await context.SaveChangesAsync(Ct);
        var access = new Access();
        var clock = TimeProvider.System;

        var deal = (await new CreateOpportunityHandler(new EfRepository<Opportunity>(context), new EfRepository<PipelineStage>(context), new EfRepository<Lead>(context), companies, access, events, clock)
            .Handle(new CreateOpportunityCommand("hq", new OpportunityInput("Press", null, "C-009", 1000m, "EGP", null, null, null, null)), Ct)).Value;
        context.ChangeTracker.Clear(); // each handler is its own request: an event left unsaved must not ride on the next one's save
        var asked = (await new RequestQuotationHandler(new EfRepository<Opportunity>(context), new EfRepository<Lead>(context), companies, new Customers(), access, events, clock)
            .Handle(new RequestQuotationCommand("hq", deal.Id, deal.Version, new QuotationRequestInput("PRESS", 2m, 30, null, null)), Ct)).Value;
        context.ChangeTracker.Clear(); // each handler is its own request: an event left unsaved must not ride on the next one's save
        await new MoveOpportunityHandler(new EfRepository<Opportunity>(context), new EfRepository<PipelineStage>(context), new EfRepository<LostReason>(context), access, events, clock)
            .Handle(new MoveOpportunityCommand("hq", deal.Id, asked.Version, "QUALIFIED", null, null), Ct);

        context.ChangeTracker.Clear(); // what the handlers saved, and nothing more: no SaveChanges of the test's own
        var written = await context.Set<OutboxMessage>().Select(m => m.Type).ToListAsync(Ct);
        written.Count(t => t == CrmEvents.OpportunityChanged).ShouldBe(3);
        written.Count(t => t == CrmEvents.QuotationRequested).ShouldBe(1);
    }
}
