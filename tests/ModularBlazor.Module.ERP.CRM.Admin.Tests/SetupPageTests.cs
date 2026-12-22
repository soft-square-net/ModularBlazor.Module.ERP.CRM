using ModularBlazor.Module.ERP.CRM.Admin.Pages;

namespace ModularBlazor.Module.ERP.CRM.Admin.Tests;

public sealed class SetupPageTests : CrmTestContext
{
    private IRenderedComponent<Setup> Open()
    {
        var page = Render<Setup>();
        page.WaitForAssertion(() => page.Find("#cr-stages tr[data-code='NEW']"));
        page.WaitForAssertion(() => page.Find("#cr-reasons tr[data-code='PRICE']"));
        return page;
    }

    [Fact]
    public void ListsStagesWithKindChanceAndStatusAndTheReasons()
    {
        var page = Open();

        page.Find("#cr-stages tr[data-code='NEW']").TextContent.ShouldContain("10%");
        page.Find("#cr-stages tr[data-code='WON']").TextContent.ShouldContain("Won");
        page.Find("#cr-stages tr[data-code='WON']").TextContent.ShouldContain("100%");
        page.Find("#cr-stages tr[data-code='OLD']").TextContent.ShouldContain("20.5%");
        page.Find("#cr-stages tr[data-code='OLD']").TextContent.ShouldContain("Inactive");
        page.Find("#cr-reasons tr[data-code='PRICE']").TextContent.ShouldContain("Price too high");
        page.FindAll("#cr-s-form").Count.ShouldBe(0);
        page.FindAll("#cr-defaults").Count.ShouldBe(0); // it has stages already
    }

    [Fact]
    public void ACompanyWithNoStagesIsOfferedTheDefaultPipeline()
    {
        Api.Answers["/api/erp-crm/setup/HQ/stages"] = "[]";
        Api.Answers["/api/erp-crm/setup/HQ/lost-reasons"] = "[]";
        var page = Render<Setup>();
        page.WaitForAssertion(() => page.Find("#cr-no-stages"));
        page.Find("#cr-no-reasons").ShouldNotBeNull();

        page.Find("#cr-defaults").Click();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-crm/setup/HQ/defaults")));
        page.WaitForAssertion(() => page.Find("#cr-stages tr[data-code='NEW']"));
        page.Find("#cr-reasons tr[data-code='OTHER']").ShouldNotBeNull();
        page.FindAll("#cr-defaults").Count.ShouldBe(0);
    }

    [Fact]
    public void ANewStageIsSavedWithItsCodeNamesKindOrderAndChance()
    {
        var page = Open();

        page.Find("#cr-s-new").Click();
        page.Find("#cr-s-order").GetAttribute("value").ShouldBe("5"); // after the last
        page.Find("#cr-s-code").Change("demo");
        page.Find("#cr-s-en").Change("Demo");
        page.Find("#cr-s-ar").Change("عرض تجريبي");
        page.Find("#cr-s-prob").Change("60");
        page.Find("#cr-s-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-crm/setup/HQ/stages")));
        var body = Api.BodyOf["/api/erp-crm/setup/HQ/stages"];
        body.ShouldContain("\"code\":\"demo\"");
        body.ShouldContain("\"kind\":\"open\"");
        body.ShouldContain("\"order\":5");
        body.ShouldContain("\"probability\":60");
    }

    [Fact]
    public void EditingAStageSendsItsVersionAndHidesTheChanceOfAWonStage()
    {
        var page = Open();

        page.Find("#cr-stages tr[data-code='NEW'] .cr-s-edit").Click();
        page.FindAll("#cr-s-code").Count.ShouldBe(0); // the code is not changed
        page.Find("#cr-s-en").Change("Fresh");
        page.Find("#cr-s-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/erp-crm/setup/HQ/stages/NEW")));
        var body = Api.BodyOf["/api/erp-crm/setup/HQ/stages/NEW"];
        body.ShouldContain("\"version\":0");
        body.ShouldContain("\"nameEn\":\"Fresh\"");

        page.WaitForAssertion(() => page.FindAll("#cr-s-form").Count.ShouldBe(0)); // back to the list
        page.Find("#cr-stages tr[data-code='WON'] .cr-s-edit").Click();
        page.FindAll("#cr-s-prob").Count.ShouldBe(0); // a won stage is always 100
    }

    [Fact]
    public void ALostReasonIsAddedAndChanged()
    {
        var page = Open();

        page.Find("#cr-r-new").Click();
        page.Find("#cr-r-code").Change("budget");
        page.Find("#cr-r-en").Change("No budget");
        page.Find("#cr-r-form").Submit();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-crm/setup/HQ/lost-reasons")));
        Api.BodyOf["/api/erp-crm/setup/HQ/lost-reasons"].ShouldContain("\"nameEn\":\"No budget\"");

        page.WaitForAssertion(() => page.FindAll("#cr-r-form").Count.ShouldBe(0));
        page.Find("#cr-reasons tr[data-code='PRICE'] .cr-r-edit").Click();
        page.Find("#cr-r-active").Change(false);
        page.Find("#cr-r-form").Submit();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/erp-crm/setup/HQ/lost-reasons/PRICE")));
        Api.BodyOf["/api/erp-crm/setup/HQ/lost-reasons/PRICE"].ShouldContain("\"isActive\":false");
    }

    [Fact]
    public void ShowsTheNamesAndKindsInArabic()
    {
        InCulture("ar", () =>
        {
            var page = Open();

            page.Find("#cr-stages tr[data-code='NEW']").TextContent.ShouldContain("جديدة");
            page.Find("#cr-stages tr[data-code='WON']").TextContent.ShouldContain("مكسوبة");
            page.Find("#cr-stages tr[data-code='OLD']").TextContent.ShouldContain("غير مفعّلة");
            page.Find("#cr-reasons tr[data-code='PRICE']").TextContent.ShouldContain("السعر مرتفع");
        });
    }
}
