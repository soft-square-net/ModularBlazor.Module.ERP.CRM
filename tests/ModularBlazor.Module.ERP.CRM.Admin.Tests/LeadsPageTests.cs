using ModularBlazor.Module.ERP.CRM.Admin.Pages;
using soft.square.net.ModularBlazor.Abstractions.MudTail;

namespace ModularBlazor.Module.ERP.CRM.Admin.Tests;

public sealed class LeadsPageTests : CrmTestContext
{
    private IRenderedComponent<Leads> Render()
    {
        var page = Render<Leads>();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-crm/leads/HQ")));
        page.WaitForAssertion(() => page.FindComponent<MudTailDataTable>());
        return page;
    }

    private IRenderedComponent<Leads> Open(string id = "7")
    {
        var page = Render();
        page.InvokeAsync(() => page.FindComponent<MudTailDataTable>().Instance.OnRowClick.InvokeAsync(id));
        page.WaitForAssertion(() => page.Find("#cr-lead-card"));
        return page;
    }

    [Fact]
    public void ListsTheLeadsWithTheirTotal()
    {
        var page = Render();

        page.Find("#cr-count").TextContent.ShouldBe("2 leads");
        page.Find("#cr-prev").HasAttribute("disabled").ShouldBeTrue();
        page.Find("#cr-next").HasAttribute("disabled").ShouldBeTrue(); // all on one page
        page.FindAll("#cr-lead-card").Count.ShouldBe(0);
    }

    [Fact]
    public void FilteringAsksTheServerForTheStatusSearchAndOnlyMine()
    {
        var page = Render();
        page.Find("#cr-f-status").Change("qualified");
        page.Find("#cr-f-search").Change("mona");
        page.Find("#cr-f-mine").Change(true);

        page.Find("#cr-filter").Submit();

        page.WaitForAssertion(() => Api.Calls.Count(c => c == ("GET", "/api/erp-crm/leads/HQ")).ShouldBe(2));
        Api.Queries.Last().ShouldContain("status=qualified");
        Api.Queries.Last().ShouldContain("search=mona");
        Api.Queries.Last().ShouldContain("owner=me");
    }

    [Fact]
    public void AChosenLeadShowsItsFactsAndContactsAndTheMovesItAllows()
    {
        var page = Open();

        page.Find("#cr-lead-card").TextContent.ShouldContain("L-000007");
        page.Find("#cr-lead-status").TextContent.ShouldBe("New");
        page.Find("#cr-lead-notes").TextContent.ShouldBe("Met at the fair");
        page.Find("#cr-contacts").TextContent.ShouldContain("Omar Said");
        page.Find("#cr-contacts").TextContent.ShouldContain("Main contact");
        page.Find("#cr-to-contacted").ShouldNotBeNull();
        page.Find("#cr-to-qualified").ShouldNotBeNull();
        page.FindAll("#cr-reopen").Count.ShouldBe(0);
    }

    [Fact]
    public void MarkingContactedSendsTheVersionAndShowsTheNewStatus()
    {
        var page = Open();

        page.Find("#cr-to-contacted").Click();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-crm/leads/HQ/7/status")));
        var body = Api.BodyOf["/api/erp-crm/leads/HQ/7/status"];
        body.ShouldContain("\"version\":2");
        body.ShouldContain("\"status\":\"contacted\"");
        page.WaitForAssertion(() => page.Find("#cr-lead-status").TextContent.ShouldBe("Contacted"));
    }

    [Fact]
    public void DisqualifyingAsksForAReason()
    {
        var page = Open();

        page.Find("#cr-disqualify").Click();
        page.Find("#cr-dq-reason").Change("No budget");
        page.Find("#cr-dq-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-crm/leads/HQ/7/status")));
        var body = Api.BodyOf["/api/erp-crm/leads/HQ/7/status"];
        body.ShouldContain("\"status\":\"disqualified\"");
        body.ShouldContain("\"reason\":\"No budget\"");
    }

    [Fact]
    public void ADisqualifiedLeadShowsItsReasonAndCanOnlyBeReopened()
    {
        var page = Open("8");

        page.Find("#cr-lead-reason").TextContent.ShouldContain("No budget this year");
        page.Find("#cr-reopen").ShouldNotBeNull();
        page.FindAll("#cr-to-qualified, #cr-disqualify").Count.ShouldBe(0);
    }

    [Fact]
    public void ANewLeadIsSavedWithItsContacts()
    {
        var page = Render();

        page.Find("#cr-new").Click();
        page.Find("#cr-l-name").Change("New One");
        page.Find("#cr-l-kind").Change("person");
        page.Find("#cr-l-source").Change("referral");
        page.Find("#cr-l-email").Change("one@example.com");
        page.Find("#cr-c-add").Click();
        page.Find(".cr-c-name").Change("Hana");
        page.Find(".cr-c-primary").Change(true);
        page.Find("#cr-l-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-crm/leads/HQ")));
        var body = Api.BodyOf["/api/erp-crm/leads/HQ"];
        body.ShouldContain("\"name\":\"New One\"");
        body.ShouldContain("\"source\":\"referral\"");
        body.ShouldContain("\"name\":\"Hana\"");
        body.ShouldContain("\"isPrimary\":true");
        page.WaitForAssertion(() => page.FindAll("#cr-l-form").Count.ShouldBe(0));
    }

    [Fact]
    public void EditingStartsFromTheLeadAndSendsItsVersion()
    {
        var page = Open();

        page.Find("#cr-edit").Click();
        page.Find("#cr-l-name").GetAttribute("value").ShouldBe("Mona Adel");
        page.Find(".cr-c-name").GetAttribute("value").ShouldBe("Omar Said");
        page.Find("#cr-l-notes").Change("Called twice");
        page.Find("#cr-l-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/erp-crm/leads/HQ/7")));
        var body = Api.BodyOf["/api/erp-crm/leads/HQ/7"];
        body.ShouldContain("\"version\":2");
        body.ShouldContain("\"notes\":\"Called twice\"");
    }

    [Fact]
    public void ShowsTheStatusAndSourceInArabic()
    {
        InCulture("ar", () =>
        {
            var page = Open();

            page.Find("#cr-lead-status").TextContent.ShouldBe("جديد");
            page.Find("#cr-lead-card").TextContent.ShouldContain("الموقع الإلكتروني");
            page.Find("#cr-edit").TextContent.ShouldBe("تعديل");
        });
    }
}
