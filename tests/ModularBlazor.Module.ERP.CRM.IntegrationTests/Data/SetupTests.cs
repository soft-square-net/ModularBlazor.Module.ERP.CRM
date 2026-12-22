using Ardalis.Result;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.CRM.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.CRM.Core.StageAggregate;
using ModularBlazor.Module.ERP.CRM.Infrastructure.Data;
using ModularBlazor.Module.ERP.CRM.UseCases;
using ModularBlazor.Module.ERP.CRM.UseCases.Companies;
using ModularBlazor.Module.ERP.CRM.UseCases.Setup;

namespace ModularBlazor.Module.ERP.CRM.IntegrationTests.Data;

/// <summary>Pipeline stages and lost reasons in a real database.</summary>
public sealed class SetupTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }

    private sealed class Fixture(CrmDbContext context)
    {
        private CompanyDirectory Companies => new(new EfRepository<CompanyCopy>(context), new NoCompanies());
        private EfRepository<T> Repo<T>() where T : class, IAggregateRoot => new(context);

        private async Task<T> SaveAsync<T>(ValueTask<T> work)
        {
            var result = await work;
            await context.SaveChangesAsync(Ct);
            return result;
        }

        public Task<Result<DefaultsDto>> DefaultsAsync(string company = "hq") => SaveAsync(new UseDefaultsHandler(Repo<PipelineStage>(), Repo<LostReason>(), Companies).Handle(new UseDefaultsCommand(company), Ct));
        public ValueTask<Result<IReadOnlyList<StageDto>>> StagesAsync(string company = "hq") => new ListStagesHandler(Repo<PipelineStage>(), Companies).Handle(new ListStagesQuery(company), Ct);
        public ValueTask<Result<IReadOnlyList<LostReasonDto>>> ReasonsAsync() => new ListLostReasonsHandler(Repo<LostReason>(), Companies).Handle(new ListLostReasonsQuery("hq"), Ct);
        public Task<Result<StageDto>> CreateStageAsync(string code, StageInput input) => SaveAsync(new CreateStageHandler(Repo<PipelineStage>(), Companies).Handle(new CreateStageCommand("hq", code, input), Ct));
        public Task<Result<StageDto>> UpdateStageAsync(string code, int version, StageInput input, bool active = true) =>
            SaveAsync(new UpdateStageHandler(Repo<PipelineStage>()).Handle(new UpdateStageCommand("hq", code, version, input, active), Ct));
        public Task<Result<LostReasonDto>> CreateReasonAsync(string code) => SaveAsync(new CreateLostReasonHandler(Repo<LostReason>(), Companies).Handle(new CreateLostReasonCommand("hq", code, new LostReasonInput("Budget", null)), Ct));
        public Task<Result<LostReasonDto>> UpdateReasonAsync(string code, int version, bool active) =>
            SaveAsync(new UpdateLostReasonHandler(Repo<LostReason>()).Handle(new UpdateLostReasonCommand("hq", code, version, new LostReasonInput("Changed", "تغيّر"), active), Ct));
    }

    private async Task<CrmDbContext> TenantAsync(string tenant)
    {
        var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        await context.SaveChangesAsync(Ct);
        return context;
    }

    private static StageInput Stage(string kind = "open", int order = 7, decimal probability = 60) => new("Demo", "عرض تجريبي", kind, order, probability);

    [Fact]
    public async Task ACompanyWithNothingGetsTheDefaultPipelineAndReasonsOnce()
    {
        await using var context = await TenantAsync("c1");
        var f = new Fixture(context);
        (await f.StagesAsync()).Value.ShouldBeEmpty();

        var made = await f.DefaultsAsync();
        var again = await f.DefaultsAsync();

        made.IsSuccess.ShouldBeTrue();
        made.Value.Stages.Select(s => (s.Code, s.Kind, s.Order, s.Probability)).ShouldBe([("NEW", "open", 1, 10m), ("QUALIFIED", "open", 2, 25m), ("PROPOSAL", "open", 3, 50m),
            ("NEGOTIATION", "open", 4, 75m), ("WON", "won", 5, 100m), ("LOST", "lost", 6, 0m)]);
        made.Value.LostReasons.Select(r => r.Code).ShouldBe(["PRICE", "COMPETITOR", "NO-BUDGET", "NO-RESPONSE", "OTHER"]);
        (await f.StagesAsync()).Value.Count.ShouldBe(6);
        (await f.ReasonsAsync()).Value.Count.ShouldBe(5);
        again.Value.Stages.Count.ShouldBe(6); // asking twice adds nothing
    }

    [Fact]
    public async Task DefaultsNeverTouchWhatACompanyAlreadySetUp()
    {
        await using var context = await TenantAsync("c2");
        var f = new Fixture(context);
        await f.CreateStageAsync("mine", Stage());

        var result = await f.DefaultsAsync();

        result.Value.Stages.Select(s => s.Code).ShouldBe(["MINE"]);   // its own stages stay as they are
        result.Value.LostReasons.Count.ShouldBe(5);                    // it had no reasons, so it gets those
        (await f.StagesAsync()).Value.Count.ShouldBe(1);
    }

    [Fact]
    public async Task ADuplicateCodeAndAnUnknownCompanyAreAnswersNotCrashes()
    {
        await using var context = await TenantAsync("c3");
        var f = new Fixture(context);

        (await f.CreateStageAsync("demo", Stage())).IsSuccess.ShouldBeTrue();
        (await f.CreateStageAsync("DEMO", Stage())).Status.ShouldBe(ResultStatus.Conflict);
        (await f.StagesAsync("xx")).Status.ShouldBe(ResultStatus.NotFound);
        await Should.ThrowAsync<DomainException>(async () => await f.CreateStageAsync("bad code", Stage()));
        await Should.ThrowAsync<DomainException>(async () => await f.CreateStageAsync("wrong", Stage(kind: "maybe")));
    }

    [Fact]
    public async Task ChangingAStageChecksTheVersionAndKeepsAWonAndALostStage()
    {
        await using var context = await TenantAsync("c4");
        var f = new Fixture(context);
        await f.DefaultsAsync();

        (await f.UpdateStageAsync("NEW", 99, Stage())).Status.ShouldBe(ResultStatus.Conflict);       // stale
        (await f.UpdateStageAsync("NOPE", 0, Stage())).Status.ShouldBe(ResultStatus.NotFound);
        var renamed = await f.UpdateStageAsync("NEW", 0, new StageInput("Fresh", "جديدة", "open", 1, 5));
        (renamed.Value.NameEn, renamed.Value.Probability, renamed.Value.Version).ShouldBe(("Fresh", 5m, 1));

        (await f.UpdateStageAsync("WON", 0, Stage("won", 5), active: false)).Status.ShouldBe(ResultStatus.Conflict);   // the only won stage
        (await f.UpdateStageAsync("LOST", 0, Stage("open", 6), active: true)).Status.ShouldBe(ResultStatus.Conflict);  // would stop being lost
        (await f.CreateStageAsync("won-2", Stage("won", 8))).IsSuccess.ShouldBeTrue();
        (await f.UpdateStageAsync("WON", 0, Stage("won", 5), active: false)).IsSuccess.ShouldBeTrue();                 // another won stage exists now
        (await f.StagesAsync()).Value.Single(s => s.Code == "WON").IsActive.ShouldBeFalse();
    }

    [Fact]
    public async Task ReasonsAreCreatedChangedAndDeactivated()
    {
        await using var context = await TenantAsync("c5");
        var f = new Fixture(context);

        var made = (await f.CreateReasonAsync("budget")).Value;
        (await f.CreateReasonAsync("BUDGET")).Status.ShouldBe(ResultStatus.Conflict);
        (made.Code, made.NameEn, made.NameAr, made.IsActive).ShouldBe(("BUDGET", "Budget", "Budget", true));

        (await f.UpdateReasonAsync("BUDGET", 5, true)).Status.ShouldBe(ResultStatus.Conflict);
        var changed = (await f.UpdateReasonAsync("BUDGET", 0, false)).Value;
        (changed.NameEn, changed.NameAr, changed.IsActive, changed.Version).ShouldBe(("Changed", "تغيّر", false, 1));
    }

    [Fact]
    public async Task EachTenantHasItsOwnPipeline()
    {
        await using var one = await TenantAsync("c6");
        await using var two = await TenantAsync("c7");
        await new Fixture(one).DefaultsAsync();

        (await new Fixture(one).StagesAsync()).Value.Count.ShouldBe(6);
        (await new Fixture(two).StagesAsync()).Value.ShouldBeEmpty();
    }
}
