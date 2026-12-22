using Ardalis.Result;
using Microsoft.EntityFrameworkCore;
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

/// <summary>Asking Sales for a quotation: the customer made in MasterData, the request event, the answers and the won deal.</summary>
public sealed class QuotationRequestTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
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

    private sealed class Customers : ICustomerService
    {
        public Dictionary<string, CustomerInfo> Known { get; } = [];
        public List<NewCustomer> Created { get; } = [];
        public Exception? Fail { get; set; }

        public Task<CustomerInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult(Known.GetValueOrDefault(code));

        public Task<CustomerInfo> CreateAsync(NewCustomer customer, CancellationToken ct)
        {
            if (Fail is not null) throw Fail;
            Created.Add(customer);
            var info = new CustomerInfo(customer.Code, customer.NameEn, customer.NameAr, true, true);
            Known[customer.Code] = info;
            return Task.FromResult(info);
        }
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

    private sealed class Fixture(CrmDbContext context)
    {
        public Events Events { get; } = new();
        public Customers MasterData { get; } = new();
        private CompanyDirectory Companies => new(new EfRepository<CompanyCopy>(context), new NoCompanies());
        private EfRepository<T> Repo<T>() where T : class, IAggregateRoot => new(context);

        private async Task<T> SaveAsync<T>(ValueTask<T> work)
        {
            var result = await work;
            await context.SaveChangesAsync(Ct);
            return result;
        }

        public async Task SetupAsync() =>
            await SaveAsync(new UseDefaultsHandler(Repo<PipelineStage>(), Repo<LostReason>(), Companies).Handle(new UseDefaultsCommand("hq"), Ct));

        public async Task<LeadDto> LeadAsync(string name = "Mona Adel") =>
            (await SaveAsync(new CreateLeadHandler(Repo<Lead>(), Companies, new Access("ann"), new Clock()).Handle(
                new CreateLeadCommand("hq", new LeadInput("person", name, null, "web", "01001234567", "mona@example.com", null, null, [new ContactInput("Omar", null, "01007654321", "omar@example.com", true)])), Ct))).Value;

        public async Task<OpportunityDto> DealAsync(int? lead, string? customer = null, decimal amount = 1000m, string currency = "egp", string? stage = null) =>
            (await SaveAsync(new CreateOpportunityHandler(Repo<Opportunity>(), Repo<PipelineStage>(), Repo<Lead>(), Companies, new Access("ann"), Events, new Clock()).Handle(
                new CreateOpportunityCommand("hq", new OpportunityInput("Printing press", lead, customer, amount, currency, null, null, null, stage)), Ct))).Value;

        public Task<Result<OpportunityDto>> AskAsync(OpportunityDto deal, QuotationRequestInput? input = null) =>
            SaveAsync(new RequestQuotationHandler(Repo<Opportunity>(), Repo<Lead>(), Companies, MasterData, new Access("ann"), Events, new Clock()).Handle(
                new RequestQuotationCommand("hq", deal.Id, deal.Version, input ?? Form), Ct));

        public static QuotationRequestInput Form { get; } = new("pen", 2m, 30, "c-100", "eg");

        public async Task AnswerAsync(Guid key, bool accepted, string? reason = null)
        {
            await new QuotationAnsweredHandler(Repo<Opportunity>(), Events).HandleAsync(Envelope(CrmEvents.QuotationAnswered, new QuotationAnswered(key, "HQ", accepted, reason)), Ct);
            await context.SaveChangesAsync(Ct);
        }

        public async Task ApprovedAsync(Guid key, string? number = "QT-2027-000001")
        {
            await new QuotationOrderApprovedHandler(Repo<Opportunity>(), Repo<PipelineStage>(), Events, new Clock()).HandleAsync(
                Envelope(CrmEvents.QuotationOrderApproved, new QuotationOrderApproved(key, "HQ", 5, number, "SO-2027-000001")), Ct);
            await context.SaveChangesAsync(Ct);
        }

        public async Task<Opportunity> ReadAsync(int id)
        {
            context.ChangeTracker.Clear();
            return await Repo<Opportunity>().FirstOrDefaultAsync(new OpportunityByIdSpec("HQ", id), Ct) ?? throw new InvalidOperationException();
        }

        private static IntegrationEnvelope Envelope(string type, object data) =>
            new(Guid.NewGuid(), type, "acme", "sales", DateTimeOffset.UnixEpoch, "test", "erp-sales", System.Text.Json.JsonSerializer.SerializeToElement(data, IntegrationEnvelope.JsonOptions));
    }

    private async Task<(CrmDbContext Context, Fixture F)> TenantAsync(string tenant)
    {
        var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        await context.SaveChangesAsync(Ct);
        var f = new Fixture(context);
        await f.SetupAsync();
        return (context, f);
    }

    [Fact]
    public async Task ADealFromALeadMakesTheLeadACustomerAndAsksSales()
    {
        var (context, f) = await TenantAsync("q1");
        await using var _ = context;
        var lead = await f.LeadAsync();
        var deal = await f.DealAsync(lead.Id);

        var asked = (await f.AskAsync(deal)).Value;

        (asked.QuotationState, asked.QuotationCustomer, asked.Version).ShouldBe(("requested", "C-100", deal.Version + 1));
        var made = f.MasterData.Created.Single();
        (made.Code, made.NameEn, made.NameAr, made.Country, made.Email, made.Phone).ShouldBe(("C-100", "Mona Adel", "Mona Adel", "EG", "omar@example.com", "01007654321")); // the main contact's
        var request = f.Events.Published.Single(e => e.Type == CrmEvents.QuotationRequested);
        var data = (QuotationRequested)request.Data;
        (data.CompanyCode, data.OpportunityNumber, data.Customer, data.Item, data.Quantity, data.UnitPrice, data.ValidUntil, data.RequestedBy).ShouldBe(
            ("HQ", deal.Number, "C-100", "PEN", 2m, 500m, new DateOnly(2027, 3, 31), "ann"));
        request.Subject.ShouldStartWith("opportunity:");
        (await f.ReadAsync(deal.Id)).Key.ShouldBe(data.Key);
        context.ChangeTracker.Clear();
        (await context.Leads.SingleAsync(l => l.Id == lead.Id, Ct)).CustomerNumber.ShouldBe("C-100");
    }

    [Fact]
    public async Task ASecondDealFromTheSameLeadReusesItsCustomer()
    {
        var (context, f) = await TenantAsync("q2");
        await using var _ = context;
        var lead = await f.LeadAsync();
        await f.AskAsync(await f.DealAsync(lead.Id));

        var second = (await f.AskAsync(await f.DealAsync(lead.Id), new QuotationRequestInput("PEN", 1m, 10, null, null))).Value;

        (second.QuotationCustomer, f.MasterData.Created.Count).ShouldBe(("C-100", 1));
    }

    [Fact]
    public async Task ADealForAnExistingCustomerChecksItIsThereAndActive()
    {
        var (context, f) = await TenantAsync("q3");
        await using var _ = context;
        f.MasterData.Known["C-009"] = new CustomerInfo("C-009", "Delta", "دلتا", true, true);
        f.MasterData.Known["C-010"] = new CustomerInfo("C-010", "Idle", "خاملة", true, false);
        f.MasterData.Known["S-001"] = new CustomerInfo("S-001", "Paper Co", "ورق", false, true);

        (await f.AskAsync(await f.DealAsync(null, "c-404"))).Status.ShouldBe(ResultStatus.Invalid);
        (await f.AskAsync(await f.DealAsync(null, "c-010"))).Status.ShouldBe(ResultStatus.Invalid);
        (await f.AskAsync(await f.DealAsync(null, "s-001"))).Status.ShouldBe(ResultStatus.Invalid);
        var ok = (await f.AskAsync(await f.DealAsync(null, "c-009"))).Value;

        (ok.QuotationCustomer, f.MasterData.Created.Count).ShouldBe(("C-009", 0));
        f.Events.Published.Count(e => e.Type == CrmEvents.QuotationRequested).ShouldBe(1);
    }

    [Fact]
    public async Task AnIncompleteOrImpossibleRequestIsRefusedBeforeAnythingIsMade()
    {
        var (context, f) = await TenantAsync("q4");
        await using var _ = context;
        var lead = await f.LeadAsync();
        var deal = await f.DealAsync(lead.Id);

        (await f.AskAsync(deal, Fixture.Form with { Item = " " })).Status.ShouldBe(ResultStatus.Invalid);
        (await f.AskAsync(deal, Fixture.Form with { Quantity = 0 })).Status.ShouldBe(ResultStatus.Invalid);
        (await f.AskAsync(deal, Fixture.Form with { ValidDays = 0 })).Status.ShouldBe(ResultStatus.Invalid);
        (await f.AskAsync(deal, Fixture.Form with { Quantity = 3m })).Status.ShouldBe(ResultStatus.Invalid); // 1000.00 does not divide into cents over 3
        (await f.AskAsync(deal, Fixture.Form with { Customer = null })).Status.ShouldBe(ResultStatus.Invalid);
        (await f.AskAsync(deal, Fixture.Form with { Country = "EGY" })).Status.ShouldBe(ResultStatus.Invalid);
        (await f.AskAsync(await f.DealAsync(lead.Id, currency: "usd"))).Status.ShouldBe(ResultStatus.Invalid);   // not the company's currency
        (await f.AskAsync(await f.DealAsync(lead.Id, amount: 0m))).Status.ShouldBe(ResultStatus.Invalid);

        f.MasterData.Created.ShouldBeEmpty();
        f.Events.Published.Count(e => e.Type == CrmEvents.QuotationRequested).ShouldBe(0);
        (await f.ReadAsync(deal.Id)).QuotationState.ShouldBe(QuotationState.None);
    }

    [Fact]
    public async Task AClosedOrAlreadyAskedDealIsRefusedAndAStaleVersionToo()
    {
        var (context, f) = await TenantAsync("q5");
        await using var _ = context;
        var lead = await f.LeadAsync();
        var deal = await f.DealAsync(lead.Id);
        var asked = (await f.AskAsync(deal)).Value;

        (await f.AskAsync(asked)).Status.ShouldBe(ResultStatus.Conflict);                         // waiting for Sales
        (await f.AskAsync(deal)).Status.ShouldBe(ResultStatus.Conflict);                          // stale version
        (await f.AskAsync(await f.DealAsync(lead.Id, stage: "WON"))).Status.ShouldBe(ResultStatus.Conflict); // not open
        f.MasterData.Created.Count.ShouldBe(1);
    }

    [Fact]
    public async Task MasterDataRefusingOrBeingDownLeavesTheDealAsItWas()
    {
        var (context, f) = await TenantAsync("q6");
        await using var _ = context;
        var lead = await f.LeadAsync();
        var deal = await f.DealAsync(lead.Id);

        f.MasterData.Fail = new MasterDataRefusedException("The party C-100 already exists.");
        var refused = await f.AskAsync(deal);
        (refused.Status, refused.ValidationErrors.Single().ErrorMessage).ShouldBe((ResultStatus.Invalid, "The party C-100 already exists."));

        f.MasterData.Fail = new MasterDataUnavailableException("MasterData could not be reached.");
        (await f.AskAsync(deal)).Status.ShouldBe(ResultStatus.Unavailable);

        f.MasterData.Fail = null;
        var read = await f.ReadAsync(deal.Id);
        (read.QuotationState, read.Version).ShouldBe((QuotationState.None, deal.Version));
        f.Events.Published.Count(e => e.Type == CrmEvents.QuotationRequested).ShouldBe(0);
        (await f.AskAsync(deal)).IsSuccess.ShouldBeTrue(); // and it can be asked again
    }

    [Fact]
    public async Task SalesAnswersMakeTheQuotationCreatedOrRejectedAndARejectedOneCanBeAskedAgain()
    {
        var (context, f) = await TenantAsync("q7");
        await using var _ = context;
        var lead = await f.LeadAsync();
        var deal = await f.DealAsync(lead.Id);
        await f.AskAsync(deal);
        var key = (await f.ReadAsync(deal.Id)).Key;

        await f.AnswerAsync(key, false, "There is no item PEN.");
        var rejected = await f.ReadAsync(deal.Id);
        (rejected.QuotationState, rejected.QuotationMessage).ShouldBe((QuotationState.Rejected, "There is no item PEN."));

        var again = (await f.AskAsync(OpportunityDto.Of(rejected))).Value;
        again.QuotationState.ShouldBe("requested");
        await f.AnswerAsync(key, true);
        var created = await f.ReadAsync(deal.Id);
        (created.QuotationState, created.QuotationMessage).ShouldBe((QuotationState.Created, null));
        f.MasterData.Created.Count.ShouldBe(1); // the customer was not made twice

        var version = created.Version;
        await f.AnswerAsync(key, false, "late duplicate");
        (await f.ReadAsync(deal.Id)).Version.ShouldBe(version); // nothing was waiting
        await f.AnswerAsync(Guid.NewGuid(), true);              // an answer for nobody
    }

    [Fact]
    public async Task AnApprovedOrderWinsTheDealAndPublishesIt()
    {
        var (context, f) = await TenantAsync("q8");
        await using var _ = context;
        var lead = await f.LeadAsync();
        var deal = await f.DealAsync(lead.Id);
        await f.AskAsync(deal);
        var key = (await f.ReadAsync(deal.Id)).Key;
        await f.AnswerAsync(key, true);
        f.Events.Published.Clear();

        await f.ApprovedAsync(key);

        var won = await f.ReadAsync(deal.Id);
        (won.StageCode, won.StageKind, won.Probability, won.QuotationState, won.QuotationNumber, won.ClosedAt).ShouldBe(("WON", StageKind.Won, 100m, QuotationState.OrderApproved, "QT-2027-000001", new DateTimeOffset(2027, 3, 1, 9, 0, 0, TimeSpan.Zero)));
        var last = won.Moves.OrderBy(m => m.At).ThenBy(m => m.Id).Last();
        (last.ToStage, last.By, last.Note).ShouldBe(("WON", "sales", "The order SO-2027-000001 was approved in Sales"));
        var published = (OpportunityChanged)f.Events.Published.Single(e => e.Type == CrmEvents.OpportunityChanged).Data;
        (published.StageCode, published.StageKind).ShouldBe(("WON", "won"));

        f.Events.Published.Clear();
        await f.ApprovedAsync(key);                       // a duplicate changes nothing
        f.Events.Published.ShouldBeEmpty();
        await f.ApprovedAsync(Guid.NewGuid());            // an order for nobody
    }

    [Fact]
    public async Task WithoutAWonStageTheDealKeepsItsStageButKnowsTheOrderWasApproved()
    {
        var (context, f) = await TenantAsync("q9");
        await using var _ = context;
        var lead = await f.LeadAsync();
        var deal = await f.DealAsync(lead.Id);
        await f.AskAsync(deal);
        var key = (await f.ReadAsync(deal.Id)).Key;
        var won = await context.Stages.SingleAsync(s => s.Code == "WON", Ct);
        won.Update(new StageDetails("Won", "Won", StageKind.Won, won.Order, 100), false);
        await context.SaveChangesAsync(Ct);

        await f.ApprovedAsync(key);

        var read = await f.ReadAsync(deal.Id);
        (read.StageKind, read.QuotationState).ShouldBe((StageKind.Open, QuotationState.OrderApproved));
    }
}
