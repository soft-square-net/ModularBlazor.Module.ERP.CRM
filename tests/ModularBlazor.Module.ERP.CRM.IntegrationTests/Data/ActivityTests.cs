using Ardalis.Result;
using Microsoft.Extensions.Options;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.CRM.Core.ActivityAggregate;
using ModularBlazor.Module.ERP.CRM.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.CRM.Core.LeadAggregate;
using ModularBlazor.Module.ERP.CRM.Core.OpportunityAggregate;
using ModularBlazor.Module.ERP.CRM.Core.StageAggregate;
using ModularBlazor.Module.ERP.CRM.Infrastructure.Data;
using ModularBlazor.Module.ERP.CRM.UseCases;
using ModularBlazor.Module.ERP.CRM.UseCases.Activities;
using ModularBlazor.Module.ERP.CRM.UseCases.Companies;
using ModularBlazor.Module.ERP.CRM.UseCases.Leads;
using ModularBlazor.Module.ERP.CRM.UseCases.Opportunities;
using ModularBlazor.Module.ERP.CRM.UseCases.Setup;

namespace ModularBlazor.Module.ERP.CRM.IntegrationTests.Data;

/// <summary>Activities in a real database: what they are about, owner, done and overdue, filtering and paging.</summary>
public sealed class ActivityTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    // "Today" for these tests is 2027-03-01.
    private static readonly DateOnly Today = new(2027, 3, 1);

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);
    }

    private sealed class Events : IIntegrationEvents
    {
        public IntegrationEnvelope Publish(string type, object data, string subject, string? unitPath = null, string? orgId = null) => null!;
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

        public async Task<int> LeadAsync()
        {
            await SaveAsync(new UseDefaultsHandler(Repo<PipelineStage>(), Repo<LostReason>(), Companies).Handle(new UseDefaultsCommand("hq"), Ct));
            var r = await SaveAsync(new CreateLeadHandler(Repo<Lead>(), Companies, new Access(user), new Clock()).Handle(
                new CreateLeadCommand("hq", new LeadInput("person", "Mona Adel", null, "web", null, null, null, null, null)), Ct));
            return r.Value.Id;
        }

        public async Task<int> OpportunityAsync(int lead)
        {
            var r = await SaveAsync(new CreateOpportunityHandler(Repo<Opportunity>(), Repo<PipelineStage>(), Repo<Lead>(), Companies, new Access(user), new Events(), new Clock()).Handle(
                new CreateOpportunityCommand("hq", new OpportunityInput("Printing press", lead, null, 1000m, null, null, null, null, null)), Ct));
            return r.Value.Id;
        }

        public Task<Result<ActivityDto>> CreateAsync(ActivityInput input) =>
            SaveAsync(new CreateActivityHandler(Repo<Activity>(), Repo<Lead>(), Repo<Opportunity>(), Companies, new Access(user), new Clock()).Handle(new CreateActivityCommand("hq", input), Ct));
        public ValueTask<Result<ActivityDto>> GetAsync(int id) => new GetActivityHandler(Repo<Activity>(), new Clock()).Handle(new GetActivityQuery("hq", id), Ct);
        public ValueTask<Result<PagedActivitiesDto>> ListAsync(string? kind = null, string? state = null, string? owner = null, string? search = null, int? lead = null, int? opportunity = null, int skip = 0, int take = 0) =>
            new ListActivitiesHandler(Repo<Activity>(), Companies, Options.Create(new CrmOptions { MaxPageSize = 100 }), new Access(user), new Clock()).Handle(
                new ListActivitiesQuery("hq", kind, state, owner, search, lead, opportunity, skip, take), Ct);
        public Task<Result<ActivityDto>> UpdateAsync(int id, int version, ActivityInput input) =>
            SaveAsync(new UpdateActivityHandler(Repo<Activity>(), new Clock()).Handle(new UpdateActivityCommand("hq", id, version, input), Ct));
        public Task<Result<ActivityDto>> DoneAsync(int id, int version, bool done) =>
            SaveAsync(new SetActivityDoneHandler(Repo<Activity>(), new Clock()).Handle(new SetActivityDoneCommand("hq", id, version, done), Ct));
    }

    private async Task<(CrmDbContext Context, Fixture F, int Lead)> TenantAsync(string tenant, string? user = "ann")
    {
        var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        await context.SaveChangesAsync(Ct);
        var f = new Fixture(context, user);
        return (context, f, await f.LeadAsync());
    }

    private static ActivityInput Call(int lead, string subject = "Call back", int days = 2, string? owner = null, bool done = false) =>
        new("call", subject, null, Today.AddDays(days), lead, null, owner, done);

    [Fact]
    public async Task AnActivityIsAssignedToWhoeverEntersItUnlessAnOwnerIsGiven()
    {
        var (context, f, lead) = await TenantAsync("a1");
        await using var _ = context;

        var mine = (await f.CreateAsync(Call(lead))).Value;
        var theirs = (await f.CreateAsync(Call(lead, owner: "bob"))).Value;

        (mine.Owner, mine.Number, mine.About, mine.IsDone, mine.IsOverdue, mine.Version).ShouldBe(("ann", $"A-{mine.Id:000000}", $"L-{lead:000000}", false, false, 0));
        theirs.Owner.ShouldBe("bob");
        (await f.GetAsync(mine.Id)).Value.Subject.ShouldBe("Call back");
        (await f.GetAsync(9999)).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task ItMustBeAboutALeadOrOpportunityThatExistsInTheCompany()
    {
        var (context, f, lead) = await TenantAsync("a2");
        await using var _ = context;
        var opp = await f.OpportunityAsync(lead);

        var forOpp = (await f.CreateAsync(new ActivityInput("meeting", "Demo", null, Today.AddDays(3), null, opp, null, false))).Value;
        forOpp.About.ShouldBe($"O-{opp:000000}");
        (await f.CreateAsync(Call(9999))).Status.ShouldBe(ResultStatus.Invalid);
        (await f.CreateAsync(new ActivityInput("task", "x", null, Today, null, 9999, null, false))).Status.ShouldBe(ResultStatus.Invalid);
        await Should.ThrowAsync<DomainException>(async () => await f.CreateAsync(new ActivityInput("task", "x", null, Today, lead, opp, null, false)));
        await Should.ThrowAsync<DomainException>(async () => await f.CreateAsync(new ActivityInput("email", "x", null, Today, lead, null, null, false)));
    }

    [Fact]
    public async Task OverdueMeansOpenAndPastItsDayAndDoneAndReopenKeepTheCount()
    {
        var (context, f, lead) = await TenantAsync("a3");
        await using var _ = context;
        var late = (await f.CreateAsync(Call(lead, "Late", days: -3))).Value;
        await f.CreateAsync(Call(lead, "Today", days: 0));
        await f.CreateAsync(Call(lead, "Later", days: 5));
        await f.CreateAsync(Call(lead, "Logged", days: -9, done: true));

        late.IsOverdue.ShouldBeTrue();
        var all = (await f.ListAsync()).Value;
        (all.Total, all.Overdue).ShouldBe((4, 1));
        (await f.ListAsync(state: "overdue")).Value.Items.Select(a => a.Subject).ShouldBe(["Late"]);
        (await f.ListAsync(state: "open")).Value.Items.Select(a => a.Subject).ShouldBe(["Late", "Today", "Later"]); // by due day
        (await f.ListAsync(state: "done")).Value.Items.Select(a => a.Subject).ShouldBe(["Logged"]);

        (await f.DoneAsync(late.Id, 7, true)).Status.ShouldBe(ResultStatus.Conflict); // stale
        var done = (await f.DoneAsync(late.Id, 0, true)).Value;
        (done.IsDone, done.IsOverdue, done.DoneAt, done.Version).ShouldBe((true, false, new DateTimeOffset(2027, 3, 1, 9, 0, 0, TimeSpan.Zero), 1));
        (await f.ListAsync()).Value.Overdue.ShouldBe(0);
        var reopened = (await f.DoneAsync(late.Id, 1, false)).Value;
        (reopened.IsDone, reopened.IsOverdue, reopened.DoneAt).ShouldBe((false, true, null));
        await Should.ThrowAsync<DomainException>(async () => await f.DoneAsync(late.Id, 2, false)); // already open
    }

    [Fact]
    public async Task ANoteIsLoggedDoneAndCannotBeReopened()
    {
        var (context, f, lead) = await TenantAsync("a4");
        await using var _ = context;

        var note = (await f.CreateAsync(new ActivityInput("note", "Met at the fair", "liked the samples", null, lead, null, null, false))).Value;

        (note.IsDone, note.DueDate, note.IsOverdue).ShouldBe((true, null, false));
        await Should.ThrowAsync<DomainException>(async () => await f.DoneAsync(note.Id, 0, false));
    }

    [Fact]
    public async Task ChangingKeepsTheKindAndTheSubjectOfTheLink()
    {
        var (context, f, lead) = await TenantAsync("a5");
        await using var _ = context;
        var made = (await f.CreateAsync(Call(lead))).Value;

        (await f.UpdateAsync(made.Id, 4, Call(lead))).Status.ShouldBe(ResultStatus.Conflict);
        var changed = (await f.UpdateAsync(made.Id, 0, Call(lead, "Call back tomorrow", days: 1))).Value;
        (changed.Subject, changed.DueDate, changed.Version, changed.Owner).ShouldBe(("Call back tomorrow", Today.AddDays(1), 1, "ann")); // the owner stays
        await Should.ThrowAsync<DomainException>(async () => await f.UpdateAsync(made.Id, 1, new ActivityInput("meeting", "x", null, Today, lead, null, null, false)));
        await Should.ThrowAsync<DomainException>(async () => await f.UpdateAsync(made.Id, 1, Call(lead + 1)));
    }

    [Fact]
    public async Task TheListFiltersByKindOwnerLinkAndSearchAndPages()
    {
        var (context, f, lead) = await TenantAsync("a6");
        await using var _ = context;
        var opp = await f.OpportunityAsync(lead);
        await f.CreateAsync(Call(lead, "Call Mona"));
        await f.CreateAsync(new ActivityInput("meeting", "Demo at the plant", null, Today.AddDays(1), null, opp, "bob", false));
        await f.CreateAsync(new ActivityInput("task", "Send the offer", null, Today.AddDays(2), null, opp, null, false));

        (await f.ListAsync()).Value.Total.ShouldBe(3);
        (await f.ListAsync(kind: "meeting")).Value.Items.Select(a => a.Subject).ShouldBe(["Demo at the plant"]);
        (await f.ListAsync(owner: "bob")).Value.Total.ShouldBe(1);
        (await f.ListAsync(owner: "me")).Value.Total.ShouldBe(2);
        (await f.ListAsync(opportunity: opp)).Value.Total.ShouldBe(2);
        (await f.ListAsync(lead: lead)).Value.Total.ShouldBe(1);
        (await f.ListAsync(search: "OFFER")).Value.Items.Select(a => a.Subject).ShouldBe(["Send the offer"]);
        await Should.ThrowAsync<DomainException>(async () => await f.ListAsync(state: "late"));
        await Should.ThrowAsync<DomainException>(async () => await f.ListAsync(kind: "email"));

        var first = (await f.ListAsync(skip: 0, take: 2)).Value;
        var second = (await f.ListAsync(skip: 2, take: 2)).Value;
        (first.Items.Count, first.Total, second.Items.Count).ShouldBe((2, 3, 1));
        first.Items.Concat(second.Items).Select(a => a.Id).Distinct().Count().ShouldBe(3);
    }

    [Fact]
    public async Task TheOverdueCountFollowsTheOwnerAndTheLinkButNotTheKindOrSearch()
    {
        var (context, f, lead) = await TenantAsync("a7");
        await using var _ = context;
        await f.CreateAsync(Call(lead, "Mine late", days: -2));
        await f.CreateAsync(Call(lead, "Bob late", days: -2, owner: "bob"));

        (await f.ListAsync()).Value.Overdue.ShouldBe(2);
        (await f.ListAsync(owner: "me")).Value.Overdue.ShouldBe(1);
        (await f.ListAsync(kind: "meeting", search: "nothing")).Value.Overdue.ShouldBe(2);
    }

    [Fact]
    public async Task EachTenantSeesOnlyItsOwnActivities()
    {
        var (one, f1, lead1) = await TenantAsync("a8");
        var (two, f2, _) = await TenantAsync("a9");
        await using var _1 = one;
        await using var _2 = two;
        await f1.CreateAsync(Call(lead1));

        (await f1.ListAsync()).Value.Total.ShouldBe(1);
        (await f2.ListAsync()).Value.Total.ShouldBe(0);
    }
}
