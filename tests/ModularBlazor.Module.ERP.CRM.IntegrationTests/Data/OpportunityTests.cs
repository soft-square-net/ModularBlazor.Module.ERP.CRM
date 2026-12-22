using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.CRM.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.CRM.Core.LeadAggregate;
using ModularBlazor.Module.ERP.CRM.Core.OpportunityAggregate;
using ModularBlazor.Module.ERP.CRM.Core.StageAggregate;
using ModularBlazor.Module.ERP.CRM.Infrastructure.Data;
using ModularBlazor.Module.ERP.CRM.UseCases;
using ModularBlazor.Module.ERP.CRM.UseCases.Companies;
using ModularBlazor.Module.ERP.CRM.UseCases.Leads;
using ModularBlazor.Module.ERP.CRM.UseCases.Opportunities;
using ModularBlazor.Module.ERP.CRM.UseCases.Setup;

namespace ModularBlazor.Module.ERP.CRM.IntegrationTests.Data;

/// <summary>Opportunities in a real database: leads and customers, stages, moves with history, lost reasons, filtering and the change event.</summary>
public sealed class OpportunityTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);
    }

    private sealed class Events : IIntegrationEvents
    {
        public List<(string Type, object Data, string Subject)> Published { get; } = [];

        public IntegrationEnvelope Publish(string type, object data, string subject, string? unitPath = null, string? orgId = null)
        {
            Published.Add((type, data, subject));
            return null!;
        }
    }

    private sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }

    private sealed class Access(string? user) : IAccessScopes
    {
        public string? UserId => user;
        public Task<bool> HasPermissionAsync(string permission, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> HasPermissionAsync(string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
        public Task<IReadOnlyList<string>> ScopesAsync(string permission, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<string>>([]);
        public Task<IReadOnlyCollection<string>> PermissionsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyCollection<string>>([]);
        public Task<bool> UserHasPermissionAsync(string userId, string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
    }

    private sealed class Fixture(CrmDbContext context, string? user = "ann")
    {
        public Events Events { get; } = new();
        private CompanyDirectory Companies => new(new EfRepository<CompanyCopy>(context), new NoCompanies());
        private EfRepository<T> Repo<T>() where T : class, IAggregateRoot => new(context);

        private async Task<T> SaveAsync<T>(ValueTask<T> work)
        {
            var result = await work;
            await context.SaveChangesAsync(Ct);
            return result;
        }

        public Task SetupAsync() => SaveAsync(new UseDefaultsHandler(Repo<PipelineStage>(), Repo<LostReason>(), Companies).Handle(new UseDefaultsCommand("hq"), Ct)).ContinueWith(_ => 0, Ct);

        public async Task<Lead> LeadAsync(string name = "Mona Adel")
        {
            var r = await SaveAsync(new CreateLeadHandler(Repo<Lead>(), Companies, new Access(user), new Clock()).Handle(
                new CreateLeadCommand("hq", new LeadInput("person", name, null, "web", null, null, null, null, null)), Ct));
            return await Repo<Lead>().FirstOrDefaultAsync(new LeadByIdSpec("HQ", r.Value.Id), Ct) ?? throw new InvalidOperationException();
        }

        public Task<Result<OpportunityDto>> CreateAsync(OpportunityInput input) =>
            SaveAsync(new CreateOpportunityHandler(Repo<Opportunity>(), Repo<PipelineStage>(), Repo<Lead>(), Companies, new Access(user), Events, new Clock()).Handle(new CreateOpportunityCommand("hq", input), Ct));
        public ValueTask<Result<OpportunityDto>> GetAsync(int id) => new GetOpportunityHandler(Repo<Opportunity>(), Repo<Lead>()).Handle(new GetOpportunityQuery("hq", id), Ct);
        public ValueTask<Result<PagedOpportunitiesDto>> ListAsync(string? stage = null, string? status = null, string? owner = null, string? search = null, int? leadId = null, int skip = 0, int take = 0) =>
            new ListOpportunitiesHandler(Repo<Opportunity>(), Companies, Options.Create(new CrmOptions { MaxPageSize = 100 }), new Access(user)).Handle(new ListOpportunitiesQuery("hq", stage, status, owner, search, leadId, skip, take), Ct);
        public Task<Result<OpportunityDto>> UpdateAsync(int id, int version, OpportunityInput input) => SaveAsync(new UpdateOpportunityHandler(Repo<Opportunity>(), Events).Handle(new UpdateOpportunityCommand("hq", id, version, input), Ct));
        public Task<Result<OpportunityDto>> MoveAsync(int id, int version, string stage, string? reason = null, string? note = null) =>
            SaveAsync(new MoveOpportunityHandler(Repo<Opportunity>(), Repo<PipelineStage>(), Repo<LostReason>(), new Access(user), Events, new Clock()).Handle(new MoveOpportunityCommand("hq", id, version, stage, reason, note), Ct));
    }

    private async Task<(CrmDbContext Context, Fixture F)> TenantAsync(string tenant, string? user = "ann")
    {
        var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        await context.SaveChangesAsync(Ct);
        var f = new Fixture(context, user);
        await f.SetupAsync();
        return (context, f);
    }

    private static OpportunityInput ForLead(int lead, string title = "Printing press", decimal amount = 100_000m, string? stage = null, string? owner = null) =>
        new(title, lead, null, amount, null, new DateOnly(2027, 6, 30), owner, null, stage);

    private static OpportunityInput ForCustomer(string customer = "C-001", string title = "Paper supply", decimal amount = 5_000m) => new(title, null, customer, amount, "usd", null, null, null, null);

    [Fact]
    public async Task ADealStartsInTheFirstOpenStageInTheCompanysCurrencyOwnedByWhoEntersIt()
    {
        var (context, f) = await TenantAsync("o1");
        await using var _ = context;
        var lead = await f.LeadAsync();

        var made = (await f.CreateAsync(ForLead(lead.Id))).Value;

        (made.StageCode, made.Probability, made.Weighted, made.Currency, made.Owner, made.Number, made.Version).ShouldBe(("NEW", 10m, 10_000m, "EGP", "ann", $"O-{made.Id:000000}", 0));
        made.LeadName.ShouldBe("Mona Adel");
        made.Moves.Select(m => m.ToStage).ShouldBe(["NEW"]);
        var fromDb = (await f.GetAsync(made.Id)).Value;
        (fromDb.LeadName, fromDb.Moves.Count).ShouldBe(("Mona Adel", 1));
    }

    [Fact]
    public async Task ACustomerDealKeepsItsCurrencyAndUpperCasedNumber()
    {
        var (context, f) = await TenantAsync("o2");
        await using var _ = context;

        var made = (await f.CreateAsync(ForCustomer("c-009"))).Value;

        (made.CustomerNumber, made.LeadId, made.Currency).ShouldBe(("C-009", null, "USD"));
    }

    [Fact]
    public async Task AnOpportunityQualifiesItsLeadAndRefusesADisqualifiedOne()
    {
        var (context, f) = await TenantAsync("o3");
        await using var _ = context;
        var lead = await f.LeadAsync();
        lead.Status.ShouldBe(LeadStatus.New);

        await f.CreateAsync(ForLead(lead.Id));
        context.ChangeTracker.Clear();
        (await context.Leads.SingleAsync(l => l.Id == lead.Id, Ct)).Status.ShouldBe(LeadStatus.Qualified);

        var bad = await f.LeadAsync("Omar");
        var tracked = await context.Leads.SingleAsync(l => l.Id == bad.Id, Ct);
        tracked.ChangeStatus(LeadStatus.Disqualified, "No budget", DateTimeOffset.UtcNow);
        await context.SaveChangesAsync(Ct);
        (await f.CreateAsync(ForLead(bad.Id))).Status.ShouldBe(ResultStatus.Conflict);
        (await f.CreateAsync(ForLead(9999))).Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task AStageThatDoesNotExistIsRefusedAndWithoutSetupThereIsNoDefault()
    {
        var (context, f) = await TenantAsync("o4");
        await using var _ = context;
        var lead = await f.LeadAsync();

        (await f.CreateAsync(ForLead(lead.Id, stage: "NOPE"))).Status.ShouldBe(ResultStatus.Invalid);
        (await f.CreateAsync(ForLead(lead.Id, stage: "proposal"))).Value.StageCode.ShouldBe("PROPOSAL");

        await using var bare = database.For("o4b");
        bare.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        await bare.SaveChangesAsync(Ct);
        (await new Fixture(bare).CreateAsync(ForCustomer())).Status.ShouldBe(ResultStatus.Invalid); // no stages at all
    }

    [Fact]
    public async Task MovingKeepsTheHistoryChecksTheLostReasonAndPublishesEachChange()
    {
        var (context, f) = await TenantAsync("o5");
        await using var _ = context;
        var made = (await f.CreateAsync(ForCustomer())).Value;

        (await f.MoveAsync(made.Id, 9, "PROPOSAL")).Status.ShouldBe(ResultStatus.Conflict);                  // stale
        (await f.MoveAsync(made.Id, 0, "NOPE")).Status.ShouldBe(ResultStatus.Invalid);                       // unknown stage
        var moved = (await f.MoveAsync(made.Id, 0, "PROPOSAL", note: "sent the offer")).Value;
        (moved.StageCode, moved.Probability, moved.Weighted, moved.Version).ShouldBe(("PROPOSAL", 50m, 2_500m, 1));

        await Should.ThrowAsync<DomainException>(async () => await f.MoveAsync(made.Id, 1, "LOST"));          // no reason
        (await f.MoveAsync(made.Id, 1, "LOST", "NOT-A-REASON")).Status.ShouldBe(ResultStatus.Invalid);       // not one of the company's
        var lost = (await f.MoveAsync(made.Id, 1, "LOST", "price")).Value;
        (lost.StageKind, lost.LostReasonCode, lost.ClosedAt, lost.Weighted).ShouldBe(("lost", "PRICE", new DateTimeOffset(2027, 3, 1, 9, 0, 0, TimeSpan.Zero), 0m));

        var reopened = (await f.MoveAsync(made.Id, 2, "NEW")).Value;
        (reopened.LostReasonCode, reopened.ClosedAt).ShouldBe((null, null));
        reopened.Moves.Select(m => (m.FromStage, m.ToStage, m.Note)).ShouldBe([(null, "NEW", null), ("NEW", "PROPOSAL", "sent the offer"), ("PROPOSAL", "LOST", null), ("LOST", "NEW", null)]);

        f.Events.Published.Count.ShouldBe(4); // created and three moves; refused ones published nothing
        f.Events.Published.ShouldAllBe(e => e.Type == "erp-crm.opportunity-changed.v1" && e.Subject.StartsWith("opportunity:"));
        var last = (OpportunityChanged)f.Events.Published[^1].Data;
        (last.CompanyCode, last.StageCode, last.StageKind, last.Probability, last.Version, last.CustomerNumber).ShouldBe(("HQ", "NEW", "open", 10m, 3, "C-009".Replace("9", "1")));
    }

    [Fact]
    public async Task ChangingTheDetailsKeepsTheStageAndTheLeadAndPublishes()
    {
        var (context, f) = await TenantAsync("o6");
        await using var _ = context;
        var lead = await f.LeadAsync();
        var made = (await f.CreateAsync(ForLead(lead.Id, stage: "NEGOTIATION"))).Value;

        (await f.UpdateAsync(made.Id, 5, ForLead(lead.Id))).Status.ShouldBe(ResultStatus.Conflict);
        (await f.UpdateAsync(made.Id, 0, ForLead(lead.Id + 1))).Status.ShouldBe(ResultStatus.Invalid); // another lead
        var changed = (await f.UpdateAsync(made.Id, 0, ForLead(lead.Id, "Printing press, phase 2", 80_000m, stage: "NEW"))).Value;

        (changed.Title, changed.Amount, changed.StageCode, changed.Weighted, changed.Version, changed.Owner).ShouldBe(("Printing press, phase 2", 80_000m, "NEGOTIATION", 60_000m, 1, "ann"));
        f.Events.Published.Count.ShouldBe(2);
    }

    [Fact]
    public async Task TheListFiltersByStageStatusOwnerLeadAndSearchAndPages()
    {
        var (context, f) = await TenantAsync("o7");
        await using var _ = context;
        var lead = await f.LeadAsync();
        var a = (await f.CreateAsync(ForLead(lead.Id, "Press A"))).Value;
        await f.CreateAsync(ForLead(lead.Id, "Press B", owner: "bob", stage: "PROPOSAL"));
        var c = (await f.CreateAsync(ForCustomer(title: "Paper supply"))).Value;
        await f.MoveAsync(c.Id, 0, "WON");

        (await f.ListAsync()).Value.Total.ShouldBe(3);
        (await f.ListAsync(stage: "proposal")).Value.Items.Select(o => o.Title).ShouldBe(["Press B"]);
        (await f.ListAsync(status: "won")).Value.Items.Select(o => o.Title).ShouldBe(["Paper supply"]);
        (await f.ListAsync(status: "open")).Value.Total.ShouldBe(2);
        (await f.ListAsync(owner: "bob")).Value.Total.ShouldBe(1);
        (await f.ListAsync(owner: "me")).Value.Total.ShouldBe(2);
        (await f.ListAsync(leadId: lead.Id)).Value.Total.ShouldBe(2);
        (await f.ListAsync(search: "PAPER")).Value.Items.Select(o => o.Id).ShouldBe([c.Id]);
        (await f.ListAsync(search: "c-001")).Value.Total.ShouldBe(1);                                  // by customer number
        await Should.ThrowAsync<DomainException>(async () => await f.ListAsync(status: "maybe"));
        var first = (await f.ListAsync(skip: 0, take: 2)).Value;
        var second = (await f.ListAsync(skip: 2, take: 2)).Value;
        (first.Items.Count, first.Total, second.Items.Count).ShouldBe((2, 3, 1));
        first.Items.Concat(second.Items).Select(o => o.Id).Distinct().Count().ShouldBe(3);
        a.Id.ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task EachTenantSeesOnlyItsOwnOpportunities()
    {
        var (one, f1) = await TenantAsync("o8");
        var (two, f2) = await TenantAsync("o9");
        await using var _1 = one;
        await using var _2 = two;
        await f1.CreateAsync(ForCustomer());

        (await f1.ListAsync()).Value.Total.ShouldBe(1);
        (await f2.ListAsync()).Value.Total.ShouldBe(0);
    }
}
