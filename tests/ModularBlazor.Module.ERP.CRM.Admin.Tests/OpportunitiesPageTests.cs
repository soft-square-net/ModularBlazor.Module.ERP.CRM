using ModularBlazor.Module.ERP.CRM.Admin.Pages;
using soft.square.net.ModularBlazor.Abstractions.MudTail;

namespace ModularBlazor.Module.ERP.CRM.Admin.Tests;

public sealed class OpportunitiesPageTests : CrmTestContext
{
    private IRenderedComponent<Opportunities> Render()
    {
        var page = Render<Opportunities>();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-crm/opportunities/HQ")));
        page.WaitForAssertion(() => page.FindComponent<MudTailDataTable>());
        return page;
    }

    private IRenderedComponent<Opportunities> Open(string id = "3")
    {
        var page = Render();
        page.InvokeAsync(() => page.FindComponent<MudTailDataTable>().Instance.OnRowClick.InvokeAsync(id));
        page.WaitForAssertion(() => page.Find("#cr-opp-card"));
        return page;
    }

    [Fact]
    public void ListsTheOpportunitiesWithTheirTotal()
    {
        var page = Render();

        page.Find("#cr-count").TextContent.ShouldBe("2 opportunities");
        page.Find("#cr-next").HasAttribute("disabled").ShouldBeTrue();
        page.FindAll("#cr-opp-card").Count.ShouldBe(0);
    }

    [Fact]
    public void FilteringAsksTheServerForTheStageStatusSearchAndOnlyMine()
    {
        var page = Render();
        page.Find("#cr-f-stage").Change("NEW");
        page.Find("#cr-f-status").Change("open");
        page.Find("#cr-f-search").Change("press");
        page.Find("#cr-f-mine").Change(true);

        page.Find("#cr-filter").Submit();

        page.WaitForAssertion(() => Api.Calls.Count(c => c == ("GET", "/api/erp-crm/opportunities/HQ")).ShouldBe(2));
        var q = Api.Queries.Last(x => x.Contains("stage="));
        q.ShouldContain("stage=NEW");
        q.ShouldContain("status=open");
        q.ShouldContain("search=press");
        q.ShouldContain("owner=me");
    }

    [Fact]
    public void AChosenOpportunityShowsItsFiguresAndHistory()
    {
        var page = Open();

        page.Find("#cr-opp-card").TextContent.ShouldContain("O-000003");
        page.Find("#cr-opp-stage").TextContent.ShouldBe("New");
        page.Find("#cr-opp-for").TextContent.ShouldBe("Lead: Mona Adel");
        page.Find("#cr-opp-amount").TextContent.ShouldBe("100,000.00 EGP");
        page.Find("#cr-opp-weighted").TextContent.ShouldBe("10,000.00 EGP");
        page.Find("#cr-opp-notes").TextContent.ShouldBe("Needs two machines");
        page.Find("#cr-moves").TextContent.ShouldContain("ann");
    }

    [Fact]
    public void ACustomerDealShowsTheCustomerAndAWonDealCannotBeMovedToItsOwnStage()
    {
        var page = Open("4");

        page.Find("#cr-opp-for").TextContent.ShouldBe("Customer: C-001");
        page.Find("#cr-m-stage").InnerHtml.ShouldNotContain("value=\"WON\"");
        page.Find("#cr-m-stage").InnerHtml.ShouldNotContain("value=\"OLD\""); // a stage no longer in use is not offered
    }

    [Fact]
    public void MovingToALostStageAsksForTheReasonAndSendsTheVersion()
    {
        var page = Open();
        page.FindAll("#cr-m-reason").Count.ShouldBe(0);

        page.Find("#cr-m-stage").Change("LOST");
        page.Find("#cr-m-reason").Change("PRICE");
        page.Find("#cr-m-note").Change("went with a rival");
        page.Find("#cr-move-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-crm/opportunities/HQ/3/move")));
        var body = Api.BodyOf["/api/erp-crm/opportunities/HQ/3/move"];
        body.ShouldContain("\"version\":1");
        body.ShouldContain("\"stage\":\"LOST\"");
        body.ShouldContain("\"lostReason\":\"PRICE\"");
        body.ShouldContain("\"note\":\"went with a rival\"");
        page.WaitForAssertion(() => page.Find("#cr-opp-lost").TextContent.ShouldBe("Lost: Price too high"));
    }

    [Fact]
    public void AMoveToAnOpenStageSendsNoReason()
    {
        var page = Open("4");

        page.Find("#cr-m-stage").Change("NEW");
        page.FindAll("#cr-m-reason").Count.ShouldBe(0);
        page.Find("#cr-move-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-crm/opportunities/HQ/4/move")));
    }

    [Fact]
    public void ANewDealForACustomerIsSaved()
    {
        var page = Render();

        page.Find("#cr-new").Click();
        page.Find("#cr-o-title").Change("New deal");
        page.Find("#cr-o-for").Change("customer");
        page.Find("#cr-o-customer").Change("C-777");
        page.Find("#cr-o-amount").Change("250");
        page.Find("#cr-o-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-crm/opportunities/HQ")));
        var body = Api.BodyOf["/api/erp-crm/opportunities/HQ"];
        body.ShouldContain("\"title\":\"New deal\"");
        body.ShouldContain("\"customerNumber\":\"C-777\"");
        body.ShouldContain("\"amount\":250");
        body.ShouldContain("\"leadId\":null");
        page.WaitForAssertion(() => page.FindAll("#cr-o-form").Count.ShouldBe(0));
    }

    [Fact]
    public void ANewDealForALeadOffersTheOpenLeads()
    {
        var page = Render();

        page.Find("#cr-new").Click();
        page.Find("#cr-o-lead").InnerHtml.ShouldContain("L-000007 - Mona Adel");
        page.Find("#cr-o-lead").InnerHtml.ShouldNotContain("Delta Trading"); // disqualified
        page.Find("#cr-o-title").Change("Press");
        page.Find("#cr-o-lead").Change("7");
        page.Find("#cr-o-form").Submit();

        page.WaitForAssertion(() => Api.BodyOf["/api/erp-crm/opportunities/HQ"].ShouldContain("\"leadId\":7"));
    }

    [Fact]
    public void EditingStartsFromTheDealKeepsTheLeadAndSendsItsVersion()
    {
        var page = Open();

        page.Find("#cr-edit").Click();
        page.Find("#cr-o-title").GetAttribute("value").ShouldBe("Printing press");
        page.FindAll("#cr-o-for, #cr-o-lead, #cr-o-stage").Count.ShouldBe(0); // who it is for and its stage are not changed here
        page.Find("#cr-o-amount").Change("90000");
        page.Find("#cr-o-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/erp-crm/opportunities/HQ/3")));
        var body = Api.BodyOf["/api/erp-crm/opportunities/HQ/3"];
        body.ShouldContain("\"version\":1");
        body.ShouldContain("\"leadId\":7");
        body.ShouldContain("\"amount\":90000");
    }

    [Fact]
    public void ADealFromANewLeadAsksForTheItemQuantityAndTheNewCustomersCodeAndCountry()
    {
        var page = Open();

        page.Find("#cr-q-item").Change("pen");
        page.Find("#cr-q-qty").Change("2");
        page.Find("#cr-q-days").Change("14");
        page.Find("#cr-q-customer").Change("C-100");
        page.Find("#cr-q-country").Change("EG");
        page.Find("#cr-q-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-crm/opportunities/HQ/3/quotation")));
        var body = Api.BodyOf["/api/erp-crm/opportunities/HQ/3/quotation"];
        body.ShouldContain("\"version\":1");
        body.ShouldContain("\"item\":\"pen\"");
        body.ShouldContain("\"quantity\":2");
        body.ShouldContain("\"validDays\":14");
        body.ShouldContain("\"customer\":\"C-100\"");
        body.ShouldContain("\"country\":\"EG\"");
        page.WaitForAssertion(() => page.Find("#cr-q-state").TextContent.ShouldBe("Quotation asked for: waiting for Sales."));
        page.FindAll("#cr-q-form").Count.ShouldBe(0); // not asked twice
    }

    [Fact]
    public void ADealForAnExistingCustomerOrALeadAlreadyACustomerAsksNoCustomerDetails()
    {
        var page = Open("10");
        page.FindAll("#cr-q-item").Count.ShouldBe(1);
        page.FindAll("#cr-q-customer, #cr-q-country").Count.ShouldBe(0);

        var again = Open("13");
        again.FindAll("#cr-q-customer, #cr-q-country").Count.ShouldBe(0);
        again.Find("#cr-q-item").ShouldNotBeNull();
    }

    [Fact]
    public void ARejectedQuotationShowsItsReasonAndCanBeAskedAgain()
    {
        var page = Open("11");

        page.Find("#cr-q-state").TextContent.ShouldBe("Sales could not make the quotation: There is no item PEN.");
        page.Find("#cr-q-state").ClassList.ShouldContain("cr-error");
        page.Find("#cr-q-form").ShouldNotBeNull();
    }

    [Fact]
    public void AWonDealShowsTheApprovedOrderAndOffersNoQuotation()
    {
        var page = Open("12");

        page.Find("#cr-q-state").TextContent.ShouldBe("The order was approved in Sales (quotation QT-2027-000001).");
        page.FindAll("#cr-q-form").Count.ShouldBe(0);
    }

    [Fact]
    public void ShowsStageNamesInArabic()
    {
        InCulture("ar", () =>
        {
            var page = Open();

            page.Find("#cr-opp-stage").TextContent.ShouldBe("جديدة");
            page.Find("#cr-opp-card").TextContent.ShouldContain("المبلغ المرجّح");
        });
    }
}
