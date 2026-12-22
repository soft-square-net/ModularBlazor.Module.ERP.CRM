using ModularBlazor.Module.ERP.CRM.Admin.Pages;
using soft.square.net.ModularBlazor.Abstractions.MudTail;

namespace ModularBlazor.Module.ERP.CRM.Admin.Tests;

public sealed class ActivitiesPageTests : CrmTestContext
{
    private IRenderedComponent<Activities> Render()
    {
        var page = Render<Activities>();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-crm/activities/HQ")));
        page.WaitForAssertion(() => page.FindComponent<MudTailDataTable>());
        return page;
    }

    private IRenderedComponent<Activities> Open(string id = "5")
    {
        var page = Render();
        page.InvokeAsync(() => page.FindComponent<MudTailDataTable>().Instance.OnRowClick.InvokeAsync(id));
        page.WaitForAssertion(() => page.Find("#cr-act-card"));
        return page;
    }

    [Fact]
    public void ListsTheActivitiesWithTheirTotalAndTheOverdueCount()
    {
        var page = Render();

        page.Find("#cr-count").TextContent.ShouldBe("2 activities");
        page.Find("#cr-overdue").TextContent.ShouldBe("1 overdue");
        page.FindAll("#cr-act-card").Count.ShouldBe(0);
    }

    [Fact]
    public void FilteringAsksTheServerForTheKindStateSearchAndOnlyMine()
    {
        var page = Render();
        page.Find("#cr-f-kind").Change("meeting");
        page.Find("#cr-f-state").Change("overdue");
        page.Find("#cr-f-search").Change("demo");
        page.Find("#cr-f-mine").Change(true);

        page.Find("#cr-filter").Submit();

        page.WaitForAssertion(() => Api.Calls.Count(c => c == ("GET", "/api/erp-crm/activities/HQ")).ShouldBe(2));
        var q = Api.Queries.Last(x => x.Contains("kind="));
        q.ShouldContain("kind=meeting");
        q.ShouldContain("state=overdue");
        q.ShouldContain("search=demo");
        q.ShouldContain("owner=me");
    }

    [Fact]
    public void AnOverdueCallShowsItsFactsAndCanBeMarkedDone()
    {
        var page = Open();

        page.Find("#cr-act-state").TextContent.ShouldBe("Overdue");
        page.Find("#cr-act-about").TextContent.ShouldBe("L-000007");
        page.Find("#cr-act-kind").TextContent.ShouldBe("Call");
        page.Find("#cr-act-notes").TextContent.ShouldBe("about the offer");

        page.Find("#cr-act-done").Click();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-crm/activities/HQ/5/done")));
        var body = Api.BodyOf["/api/erp-crm/activities/HQ/5/done"];
        body.ShouldContain("\"version\":2");
        body.ShouldContain("\"done\":true");
        page.WaitForAssertion(() => page.Find("#cr-act-state").TextContent.ShouldBe("Done"));
        page.Find("#cr-act-done").TextContent.ShouldBe("Reopen");
    }

    [Fact]
    public void ANoteHasNoDoneButton()
    {
        var page = Open("6");

        page.Find("#cr-act-about").TextContent.ShouldBe("O-000003");
        page.FindAll("#cr-act-done").Count.ShouldBe(0);
        page.Find("#cr-act-state").TextContent.ShouldBe("Done");
    }

    [Fact]
    public void ANewTaskForALeadIsSavedWithItsDueDay()
    {
        var page = Render();

        page.Find("#cr-new").Click();
        page.Find("#cr-a-kind").Change("task");
        page.Find("#cr-a-lead").InnerHtml.ShouldContain("L-000007 - Mona Adel");
        page.Find("#cr-a-lead").Change("7");
        page.Find("#cr-a-subject").Change("Send offer");
        page.Find("#cr-a-due").Change("2027-03-10");
        page.Find("#cr-a-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-crm/activities/HQ")));
        var body = Api.BodyOf["/api/erp-crm/activities/HQ"];
        body.ShouldContain("\"kind\":\"task\"");
        body.ShouldContain("\"subject\":\"Send offer\"");
        body.ShouldContain("\"dueDate\":\"2027-03-10\"");
        body.ShouldContain("\"leadId\":7");
        body.ShouldContain("\"opportunityId\":null");
        body.ShouldContain("\"done\":false");
        page.WaitForAssertion(() => page.FindAll("#cr-a-form").Count.ShouldBe(0));
    }

    [Fact]
    public void ANoteOffersNoDueDayOrDoneChoiceAndAnOpportunityCanBeChosen()
    {
        var page = Render();

        page.Find("#cr-new").Click();
        page.Find("#cr-a-kind").Change("note");
        page.FindAll("#cr-a-due, #cr-a-done").Count.ShouldBe(0);
        page.Find("#cr-a-about").Change("opportunity");
        page.Find("#cr-a-opp").InnerHtml.ShouldContain("O-000003 - Printing press");
        page.Find("#cr-a-opp").Change("3");
        page.Find("#cr-a-subject").Change("Met at the fair");
        page.Find("#cr-a-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-crm/activities/HQ")));
        var body = Api.BodyOf["/api/erp-crm/activities/HQ"];
        body.ShouldContain("\"kind\":\"note\"");
        body.ShouldContain("\"dueDate\":null");
        body.ShouldContain("\"opportunityId\":3");
    }

    [Fact]
    public void EditingStartsFromTheActivityKeepsWhatItIsAboutAndSendsItsVersion()
    {
        var page = Open();

        page.Find("#cr-edit").Click();
        page.Find("#cr-a-subject").GetAttribute("value").ShouldBe("Call back");
        page.Find("#cr-a-due").GetAttribute("value").ShouldBe("2027-02-27");
        page.FindAll("#cr-a-kind, #cr-a-about, #cr-a-lead, #cr-a-done").Count.ShouldBe(0); // kind and link are not changed here
        page.Find("#cr-a-subject").Change("Call back now");
        page.Find("#cr-a-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/erp-crm/activities/HQ/5")));
        var body = Api.BodyOf["/api/erp-crm/activities/HQ/5"];
        body.ShouldContain("\"version\":2");
        body.ShouldContain("\"leadId\":7");
        body.ShouldContain("\"subject\":\"Call back now\"");
    }

    [Fact]
    public void ShowsTheKindAndStateInArabic()
    {
        InCulture("ar", () =>
        {
            var page = Open();

            page.Find("#cr-act-state").TextContent.ShouldBe("متأخرة");
            page.Find("#cr-act-kind").TextContent.ShouldBe("مكالمة");
        });
    }
}
