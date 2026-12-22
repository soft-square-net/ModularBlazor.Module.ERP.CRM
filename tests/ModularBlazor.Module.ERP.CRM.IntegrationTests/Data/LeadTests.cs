using Ardalis.Result;
using Microsoft.Extensions.Options;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.CRM.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.CRM.Core.LeadAggregate;
using ModularBlazor.Module.ERP.CRM.Infrastructure.Data;
using ModularBlazor.Module.ERP.CRM.UseCases;
using ModularBlazor.Module.ERP.CRM.UseCases.Companies;
using ModularBlazor.Module.ERP.CRM.UseCases.Leads;

namespace ModularBlazor.Module.ERP.CRM.IntegrationTests.Data;

/// <summary>Leads in a real database: entering, owner, filtering and paging, contacts and status moves.</summary>
public sealed class LeadTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);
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
        private CompanyDirectory Companies => new(new EfRepository<CompanyCopy>(context), new NoCompanies());
        private EfRepository<T> Repo<T>() where T : class, IAggregateRoot => new(context);

        private async Task<T> SaveAsync<T>(ValueTask<T> work)
        {
            var result = await work;
            await context.SaveChangesAsync(Ct);
            return result;
        }

        public Task<Result<LeadDto>> CreateAsync(LeadInput input, string company = "hq") =>
            SaveAsync(new CreateLeadHandler(Repo<Lead>(), Companies, new Access(user), new Clock()).Handle(new CreateLeadCommand(company, input), Ct));
        public ValueTask<Result<LeadDto>> GetAsync(int id, string company = "hq") => new GetLeadHandler(Repo<Lead>()).Handle(new GetLeadQuery(company, id), Ct);
        public ValueTask<Result<PagedLeadsDto>> ListAsync(string? status = null, string? owner = null, string? search = null, int skip = 0, int take = 0, int maxPage = 100) =>
            new ListLeadsHandler(Repo<Lead>(), Companies, Options.Create(new CrmOptions { MaxPageSize = maxPage }), new Access(user)).Handle(new ListLeadsQuery("hq", status, owner, search, skip, take), Ct);
        public Task<Result<LeadDto>> UpdateAsync(int id, int version, LeadInput input) => SaveAsync(new UpdateLeadHandler(Repo<Lead>()).Handle(new UpdateLeadCommand("hq", id, version, input), Ct));
        public Task<Result<LeadDto>> MoveAsync(int id, int version, string status, string? reason = null) =>
            SaveAsync(new ChangeLeadStatusHandler(Repo<Lead>(), new Clock()).Handle(new ChangeLeadStatusCommand("hq", id, version, status, reason), Ct));
    }

    private async Task<CrmDbContext> TenantAsync(string tenant)
    {
        var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        await context.SaveChangesAsync(Ct);
        return context;
    }

    private static LeadInput Input(string name = "Mona Adel", string? source = "web", string? owner = null, string kind = "person", IReadOnlyList<ContactInput>? contacts = null, string? email = null) =>
        new(kind, name, "Nile Press", source, "01001234567", email, owner, null, contacts);

    [Fact]
    public async Task ALeadIsOwnedByWhoeverEntersItUnlessAnOwnerIsGiven()
    {
        await using var context = await TenantAsync("l1");
        var f = new Fixture(context, "ann");

        var mine = (await f.CreateAsync(Input())).Value;
        var theirs = (await f.CreateAsync(Input("Omar", owner: "bob"))).Value;

        (mine.Owner, mine.Status, mine.Number, mine.Version).ShouldBe(("ann", "new", $"L-{mine.Id:000000}", 0));
        theirs.Owner.ShouldBe("bob");
        (await f.GetAsync(mine.Id)).Value.Name.ShouldBe("Mona Adel");
        (await f.GetAsync(999)).Status.ShouldBe(ResultStatus.NotFound);
        (await f.CreateAsync(Input(), company: "xx")).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task ContactsAreKeptWithTheLeadAndReplacedWhenItIsChanged()
    {
        await using var context = await TenantAsync("l2");
        var f = new Fixture(context);
        var made = (await f.CreateAsync(Input(contacts: [new("Omar", "CEO", "01001234567", "omar@example.com", true), new("Sara", null, null, null, false)]))).Value;
        made.Contacts.Select(c => (c.Name, c.IsPrimary)).ShouldBe([("Omar", true), ("Sara", false)]);

        (await f.UpdateAsync(made.Id, 7, Input())).Status.ShouldBe(ResultStatus.Conflict); // stale
        var changed = (await f.UpdateAsync(made.Id, 0, Input("Mona A.", contacts: [new("Hana", null, null, null, false)]))).Value;

        (changed.Name, changed.Version, changed.Owner).ShouldBe(("Mona A.", 1, "ann")); // the owner stays when none is given
        (await f.GetAsync(made.Id)).Value.Contacts.Select(c => c.Name).ShouldBe(["Hana"]);
        await using var again = database.For("l2");
        again.Leads.SelectMany(l => l.Contacts).Count().ShouldBe(1); // the old contacts are gone, not orphaned
    }

    [Fact]
    public async Task TheListFiltersByStatusOwnerAndSearchAndPages()
    {
        await using var context = await TenantAsync("l3");
        var f = new Fixture(context, "ann");
        var mona = (await f.CreateAsync(Input("Mona Adel", email: "mona@example.com"))).Value;
        await f.CreateAsync(Input("Omar Said", owner: "bob"));
        await f.CreateAsync(Input("Sara Nabil", kind: "company"));
        await f.MoveAsync(mona.Id, 0, "contacted");

        (await f.ListAsync()).Value.Total.ShouldBe(3);
        (await f.ListAsync(status: "contacted")).Value.Items.Select(l => l.Name).ShouldBe(["Mona Adel"]);
        (await f.ListAsync(owner: "bob")).Value.Items.Select(l => l.Name).ShouldBe(["Omar Said"]);
        (await f.ListAsync(owner: "me")).Value.Total.ShouldBe(2);                              // ann's
        (await f.ListAsync(search: "SAID")).Value.Items.Select(l => l.Name).ShouldBe(["Omar Said"]);   // any case
        (await f.ListAsync(search: "mona@")).Value.Items.Count.ShouldBe(1);                    // by e-mail
        (await f.ListAsync(search: "01001")).Value.Total.ShouldBe(3);                          // by phone
        await Should.ThrowAsync<DomainException>(async () => await f.ListAsync(status: "bogus")); // the API answers 409 with the reason

        var first = (await f.ListAsync(skip: 0, take: 2)).Value;
        var second = (await f.ListAsync(skip: 2, take: 2)).Value;
        (first.Items.Count, first.Total, second.Items.Count).ShouldBe((2, 3, 1));
        first.Items.Concat(second.Items).Select(l => l.Id).Distinct().Count().ShouldBe(3);     // newest first, no repeats
        (await f.ListAsync(take: 50, maxPage: 2)).Value.Items.Count.ShouldBe(2);                // the module's page limit wins
    }

    [Fact]
    public async Task StatusMovesAreCheckedAndDisqualifyingKeepsItsReason()
    {
        await using var context = await TenantAsync("l4");
        var f = new Fixture(context);
        var lead = (await f.CreateAsync(Input())).Value;

        (await f.MoveAsync(lead.Id, 5, "contacted")).Status.ShouldBe(ResultStatus.Conflict);
        var contacted = (await f.MoveAsync(lead.Id, 0, "contacted")).Value;
        await Should.ThrowAsync<DomainException>(async () => await f.MoveAsync(lead.Id, contacted.Version, "disqualified")); // no reason
        var out_ = (await f.MoveAsync(lead.Id, contacted.Version, "disqualified", "No budget")).Value;
        (out_.Status, out_.DisqualifiedReason).ShouldBe(("disqualified", "No budget"));
        await Should.ThrowAsync<DomainException>(async () => await f.MoveAsync(lead.Id, out_.Version, "qualified"));
        var reopened = (await f.MoveAsync(lead.Id, out_.Version, "new")).Value;
        (reopened.Status, reopened.DisqualifiedReason).ShouldBe(("new", null));
        await Should.ThrowAsync<DomainException>(async () => await f.MoveAsync(lead.Id, reopened.Version, "maybe"));
    }

    [Fact]
    public async Task EachTenantSeesOnlyItsOwnLeads()
    {
        await using var one = await TenantAsync("l5");
        await using var two = await TenantAsync("l6");
        await new Fixture(one).CreateAsync(Input());

        (await new Fixture(one).ListAsync()).Value.Total.ShouldBe(1);
        (await new Fixture(two).ListAsync()).Value.Total.ShouldBe(0);
    }
}
