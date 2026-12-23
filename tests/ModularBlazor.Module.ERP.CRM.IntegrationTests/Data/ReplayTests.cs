using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Data;
using soft.square.net.WebApi.Data.Messaging;
using ModularBlazor.Module.ERP.CRM.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.CRM.Core.OpportunityAggregate;
using ModularBlazor.Module.ERP.CRM.Core.StageAggregate;
using ModularBlazor.Module.ERP.CRM.Infrastructure.Data;
using ModularBlazor.Module.ERP.CRM.UseCases;
using ModularBlazor.Module.ERP.CRM.UseCases.Companies;
using ModularBlazor.Module.ERP.CRM.UseCases.Opportunities;
using ModularBlazor.Module.ERP.CRM.UseCases.Setup;

namespace ModularBlazor.Module.ERP.CRM.IntegrationTests.Data;

/// <summary>
/// With the platform's real integration events: a replay writes one outbox row per opportunity, through its own save, and changes no record. Its own database (class fixture), so the
/// outbox rows of the other tests do not mix with these.
/// </summary>
public sealed class ReplayTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }

    [Fact]
    public async Task ReplayWritesEveryOpportunityOfTheCompanyToTheOutboxAndChangesNothing()
    {
        await using var context = database.For("replay1");
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        await context.SaveChangesAsync(Ct);
        var companies = new CompanyDirectory(new EfRepository<CompanyCopy>(context), new NoCompanies());
        await new UseDefaultsHandler(new EfRepository<PipelineStage>(context), new EfRepository<LostReason>(context), companies).Handle(new UseDefaultsCommand("hq"), Ct);
        await context.SaveChangesAsync(Ct);
        var stages = await context.Stages.Where(s => s.CompanyCode == "HQ").ToListAsync(Ct);
        var open = stages.Where(s => s.Kind == StageKind.Open).OrderBy(s => s.Order).First();
        var won = stages.First(s => s.Kind == StageKind.Won);
        var at = new DateTimeOffset(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);
        var other = PipelineStage.Create("ZZ", "NEW", new StageDetails("New", "جديدة", StageKind.Open, 1, 10));
        foreach (var (company, stage, title) in new[] { ("HQ", open, "One"), ("HQ", open, "Two"), ("HQ", won, "Three"), ("ZZ", other, "Elsewhere") })
            context.Add(Opportunity.Create(company, new OpportunityDetails(title, null, "C-001", 1000m, "EGP", null, "ann", null), stage, "ann", at));
        await context.SaveChangesAsync(Ct);
        context.ChangeTracker.Clear();
        var events = new IntegrationEvents<CrmDbContext>(context, new IntegrationEventContext(), new IntegrationEventsSettings<CrmDbContext>(new IntegrationEventsOptions { Source = "erp-crm" }));

        var replay = (await new ReplayHandler(new EfRepository<Opportunity>(context), companies, Microsoft.Extensions.Options.Options.Create(new CrmOptions { MaxPageSize = 2 }), events)
            .Handle(new ReplayCommand("hq"), Ct)).Value;

        replay.Sent.Select(s => (s.Event, s.Count)).ShouldBe([(CrmEvents.OpportunityChanged, 3)]); // three pages' worth over two pages, the other company's left out
        context.ChangeTracker.Clear(); // what the handler saved, and nothing more: no SaveChanges of the test's own
        var rows = await context.Set<OutboxMessage>().Where(m => m.Type == CrmEvents.OpportunityChanged).ToListAsync(Ct);
        rows.Count.ShouldBe(3);
        var sent = rows.Select(r => System.Text.Json.JsonSerializer.Deserialize<OpportunityChanged>(System.Text.Json.JsonDocument.Parse(r.Envelope).RootElement.GetProperty("data").GetRawText(), IntegrationEnvelope.JsonOptions)!).ToList();
        sent.Select(s => s.Title).Order().ShouldBe(["One", "Three", "Two"]);
        sent.ShouldAllBe(s => s.CompanyCode == "HQ");
        sent.Single(s => s.Title == "Three").StageKind.ShouldBe("won");
        var stored = await context.Set<Opportunity>().Where(o => o.CompanyCode == "HQ").ToDictionaryAsync(o => o.Key, o => o.Version, Ct);
        sent.ShouldAllBe(s => stored[s.Key] == s.Version); // the record's own version, which no replay changes
    }
}
