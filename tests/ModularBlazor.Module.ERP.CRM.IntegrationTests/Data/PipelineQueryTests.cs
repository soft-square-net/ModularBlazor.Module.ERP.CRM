using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.CRM.Core.ActivityAggregate;
using ModularBlazor.Module.ERP.CRM.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.CRM.Core.OpportunityAggregate;
using ModularBlazor.Module.ERP.CRM.Core.StageAggregate;
using ModularBlazor.Module.ERP.CRM.Infrastructure.Data;
using ModularBlazor.Module.ERP.CRM.UseCases;
using ModularBlazor.Module.ERP.CRM.UseCases.Companies;
using ModularBlazor.Module.ERP.CRM.UseCases.Pipeline;
using ModularBlazor.Module.ERP.CRM.UseCases.Setup;

namespace ModularBlazor.Module.ERP.CRM.IntegrationTests.Data;

/// <summary>The pipeline figures read from the database: the company's deals, its stages, who owns them and the overdue activities.</summary>
public sealed class PipelineQueryTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateTimeOffset At = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);

    private sealed class Clock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2027, 3, 15, 9, 0, 0, TimeSpan.Zero);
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

    private async Task<(CrmDbContext Context, GetPipelineHandler Handler)> TenantAsync(string tenant, string user = "ann")
    {
        var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        await context.SaveChangesAsync(Ct);
        var companies = new CompanyDirectory(new EfRepository<CompanyCopy>(context), new NoCompanies());
        await new UseDefaultsHandler(new EfRepository<PipelineStage>(context), new EfRepository<LostReason>(context), companies).Handle(new UseDefaultsCommand("hq"), Ct);
        await context.SaveChangesAsync(Ct);
        var stages = await context.Stages.ToDictionaryAsync(s => s.Code, Ct);
        var open = stages.Values.Where(s => s.Kind == StageKind.Open).OrderBy(s => s.Order).First();
        var won = stages.Values.First(s => s.Kind == StageKind.Won);
        var lost = stages.Values.First(s => s.Kind == StageKind.Lost);

        Opportunity Add(decimal amount, string owner, PipelineStage? to = null, string? close = null, string currency = "EGP")
        {
            var o = Opportunity.Create("HQ", new OpportunityDetails("Deal", null, "C-001", amount, currency, close is null ? null : DateOnly.Parse(close), owner, null), open, owner, At);
            if (to is not null) o.MoveTo(to, to.Kind == StageKind.Lost ? "PRICE" : null, null, owner, At);
            context.Add(o);
            return o;
        }
        Add(1000m, "ann", close: "2027-04-10");
        Add(2000m, "bob", close: "2027-04-20");
        Add(500m, "ann", close: "2027-03-01");
        Add(700m, "ann", won);
        Add(300m, "bob", lost);
        Add(99m, "ann", currency: "USD");
        await context.SaveChangesAsync(Ct);
        var about = (await context.Opportunities.OrderBy(o => o.Id).FirstAsync(Ct)).Id;
        context.Add(Activity.Create("HQ", new ActivityDetails(ActivityKind.Task, "Call back", null, new DateOnly(2027, 3, 10), null, about, "ann"), false, At));
        context.Add(Activity.Create("HQ", new ActivityDetails(ActivityKind.Task, "Old", null, new DateOnly(2027, 3, 1), null, about, "bob"), false, At));
        context.Add(Activity.Create("HQ", new ActivityDetails(ActivityKind.Task, "Later", null, new DateOnly(2027, 4, 1), null, about, "ann"), false, At));
        await context.SaveChangesAsync(Ct);
        context.ChangeTracker.Clear();
        return (context, new GetPipelineHandler(new EfRepository<Opportunity>(context), new EfRepository<PipelineStage>(context), new EfRepository<Activity>(context), companies, new Access(user), new Clock()));
    }

    [Fact]
    public async Task TheWholeCompanyHasItsStagesForecastWinRateAndOverdueActivities()
    {
        var (context, handler) = await TenantAsync("p1");
        await using var _ = context;

        var report = (await handler.Handle(new GetPipelineQuery("hq", null, null, null), Ct)).Value;

        (report.CompanyCode, report.Currency, report.OpenDeals, report.OpenAmount, report.PastExpectedClose, report.OtherCurrency, report.OverdueActivities).ShouldBe(("HQ", "EGP", 3, 3500m, 1, 1, 2));
        (report.WinRate.Won, report.WinRate.Lost, report.WinRate.RateByCount).ShouldBe((1, 1, 50.0m));
        report.Forecast.Select(m => (m.Month, m.Deals)).ShouldBe([("2027-03", 1), ("2027-04", 2)]);
        report.Stages.Sum(s => s.Deals).ShouldBe(5);
    }

    [Fact]
    public async Task OnlyMineFiltersDealsAndActivitiesByTheSignedInUser()
    {
        var (context, handler) = await TenantAsync("p2", "bob");
        await using var _ = context;

        var report = (await handler.Handle(new GetPipelineQuery("HQ", "me", null, null), Ct)).Value;

        (report.Owner, report.OpenDeals, report.OpenAmount, report.WinRate.Won, report.WinRate.Lost, report.OverdueActivities).ShouldBe(("bob", 1, 2000m, 0, 1, 1));
    }

    [Fact]
    public async Task ABackwardsPeriodAndAnUnknownCompanyAreRefused()
    {
        var (context, handler) = await TenantAsync("p3");
        await using var _ = context;

        (await handler.Handle(new GetPipelineQuery("HQ", null, new DateOnly(2027, 5, 1), new DateOnly(2027, 4, 1)), Ct)).Status.ShouldBe(ResultStatus.Invalid);
        (await handler.Handle(new GetPipelineQuery("NOPE", null, null, null), Ct)).IsSuccess.ShouldBeFalse();
    }
}
