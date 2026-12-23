using Microsoft.Extensions.Options;
using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.CRM.Core;
using ModularBlazor.Module.ERP.CRM.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.CRM.Core.OpportunityAggregate;
using ModularBlazor.Module.ERP.CRM.Core.StageAggregate;
using ModularBlazor.Module.ERP.CRM.UseCases;
using ModularBlazor.Module.ERP.CRM.UseCases.Companies;
using ModularBlazor.Module.ERP.CRM.UseCases.Opportunities;

namespace ModularBlazor.Module.ERP.CRM.UnitTests;

public sealed class ReplayHandlers
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateTimeOffset At = new(2026, 12, 23, 9, 0, 0, TimeSpan.Zero);
    private static readonly PipelineStage Open = PipelineStage.Create("HQ", "NEW", new StageDetails("New", "جديدة", StageKind.Open, 1, 10));
    private static readonly PipelineStage Won = PipelineStage.Create("HQ", "WON", new StageDetails("Won", "مكسوبة", StageKind.Won, 5, 100));

    private readonly IRepository<Opportunity> _opportunities = Substitute.For<IRepository<Opportunity>>();
    private readonly IRepository<CompanyCopy> _copies = Substitute.For<IRepository<CompanyCopy>>();
    private readonly ICompanyLookup _masterData = Substitute.For<ICompanyLookup>();
    private readonly IIntegrationEvents _events = Substitute.For<IIntegrationEvents>();

    private ReplayHandler Handler(int pageSize) => new(_opportunities, new CompanyDirectory(_copies, _masterData), Options.Create(new CrmOptions { MaxPageSize = pageSize }), _events);

    private static Opportunity Deal(string title, PipelineStage? to = null)
    {
        var o = Opportunity.Create("HQ", new OpportunityDetails(title, null, "C-001", 1000m, "EGP", null, "ann", null), Open, "ann", At);
        if (to is not null) o.MoveTo(to, null, null, "ann", At);
        return o;
    }

    private List<object> Data() =>
        [.. _events.ReceivedCalls().Where(c => c.GetMethodInfo().Name == nameof(IIntegrationEvents.Publish) && (string)c.GetArguments()[0]! == CrmEvents.OpportunityChanged).Select(c => c.GetArguments()[1]!)];

    [Fact]
    public async Task SendsEveryOpportunityOfThePageWhateverItsStageWithItsVersionAndSavesAfterEachPage()
    {
        _copies.FirstOrDefaultAsync(Arg.Any<CompanyByCodeSpec>(), Arg.Any<CancellationToken>()).Returns(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        var moved = Deal("Moved", Won);
        _opportunities.ListAsync(Arg.Any<OpportunitiesOfCompanyPageSpec>(), Arg.Any<CancellationToken>()).Returns([Deal("A"), moved], [Deal("C")]);

        var result = await Handler(2).Handle(new ReplayCommand("hq"), Ct);

        (result.Value.Company, result.Value.Sent.Single().Event, result.Value.Sent.Single().Count).ShouldBe(("HQ", CrmEvents.OpportunityChanged, 3));
        var sent = Data().Cast<OpportunityChanged>().ToList();
        sent.Select(s => s.Title).ShouldBe(["A", "Moved", "C"]);
        sent.Single(s => s.Title == "Moved").StageKind.ShouldBe("won");
        sent.Single(s => s.Title == "Moved").Version.ShouldBe(moved.Version);
        await _opportunities.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>()); // a full page, then a short one
    }

    [Fact]
    public async Task SendsNothingForACompanyWithNoOpportunityAndNothingForAnUnknownCompany()
    {
        _copies.FirstOrDefaultAsync(Arg.Any<CompanyByCodeSpec>(), Arg.Any<CancellationToken>()).Returns(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        _opportunities.ListAsync(Arg.Any<OpportunitiesOfCompanyPageSpec>(), Arg.Any<CancellationToken>()).Returns([]);
        (await Handler(100).Handle(new ReplayCommand("HQ"), Ct)).Value.Sent.Single().Count.ShouldBe(0);

        _copies.FirstOrDefaultAsync(Arg.Any<CompanyByCodeSpec>(), Arg.Any<CancellationToken>()).Returns((CompanyCopy?)null);
        (await Handler(100).Handle(new ReplayCommand("ZZ"), Ct)).Status.ShouldBe(ResultStatus.NotFound);
        Data().ShouldBeEmpty();
    }

    [Fact]
    public void ReplayIsItsOwnPermissionAndIsBlockedWhileActing()
    {
        CrmPermissions.All.Single(p => p.Name == CrmPermissions.Replay).BlockedWhileActing.ShouldBeTrue();
        CrmPermissions.Replay.ShouldBe("erp-crm.replay");
        new[] { CrmPermissions.OpportunityRead, CrmPermissions.OpportunityWrite }.ShouldNotContain(CrmPermissions.Replay);
    }
}
