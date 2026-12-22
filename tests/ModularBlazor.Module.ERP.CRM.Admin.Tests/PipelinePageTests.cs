using ModularBlazor.Module.ERP.CRM.Admin.Pages;
using soft.square.net.ModularBlazor.Abstractions.MudTail;

namespace ModularBlazor.Module.ERP.CRM.Admin.Tests;

public sealed class PipelinePageTests : CrmTestContext
{
    private IRenderedComponent<Pipeline> Render()
    {
        var page = Render<Pipeline>();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-crm/pipeline/HQ")));
        page.WaitForAssertion(() => page.Find("#cr-summary"));
        return page;
    }

    [Fact]
    public void ShowsTheSummaryFiguresAndTheWarnings()
    {
        var page = Render();

        page.Find("#cr-open-deals").TextContent.ShouldBe("2");
        page.Find("#cr-open-amount").TextContent.ShouldBe("1,500.00");
        page.Find("#cr-open-weighted").TextContent.ShouldBe("150.00");
        page.Find("#cr-rate-count").TextContent.ShouldBe("50.0 %");
        page.Find("#cr-rate-amount").TextContent.ShouldBe("70.0 %");
        page.Find("#cr-won-lost").TextContent.ShouldBe("1 / 1");
        page.Find("#cr-past").TextContent.ShouldBe("1 open deals are past their expected close day.");
        page.Find("#cr-overdue").TextContent.ShouldBe("2 activities are overdue.");
        page.Find("#cr-other").TextContent.ShouldBe("1 deals in another currency are left out of these figures.");
    }

    [Fact]
    public void HasATableForTheStagesAndOneForTheForecast()
    {
        var page = Render();

        page.WaitForAssertion(() => page.FindComponents<MudTailDataTable>().Count.ShouldBe(2));
    }

    [Fact]
    public void ThePeriodAndOnlyMineGoToTheServer()
    {
        var page = Render();
        Api.Queries.Clear();

        page.Find("#cr-f-from").Change("2027-01-01");
        page.Find("#cr-f-to").Change("2027-02-28");
        page.Find("#cr-f-mine").Change(true);
        page.Find("#cr-filter").Submit();

        page.WaitForAssertion(() => Api.Queries.ShouldContain(q => q.Contains("owner=me") && q.Contains("from=2027-01-01") && q.Contains("to=2027-02-28")));
    }

    [Fact]
    public void ExportAsksForTheWorkbookAndOffersItForDownload()
    {
        var page = Render();
        page.FindAll("#cr-download").Count.ShouldBe(0);

        page.Find("#cr-export").Click();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-crm/pipeline/HQ/export")));
        page.WaitForAssertion(() =>
        {
            page.Find("#cr-download").GetAttribute("download").ShouldBe("pipeline-HQ.xlsx");
            page.Find("#cr-download").GetAttribute("href").ShouldBe("data:application/vnd.openxmlformats-officedocument.spreadsheetml.sheet;base64,UEs=");
        });
    }
}
