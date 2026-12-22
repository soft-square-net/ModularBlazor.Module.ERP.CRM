using ModularBlazor.Module.ERP.CRM.Core;
using ModularBlazor.Module.ERP.CRM.Core.LeadAggregate;
using ModularBlazor.Module.ERP.CRM.Core.OpportunityAggregate;
using ModularBlazor.Module.ERP.CRM.Core.StageAggregate;

namespace ModularBlazor.Module.ERP.CRM.UnitTests;

public sealed class QuotationRules
{
    private static readonly DateTimeOffset At = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);

    private static PipelineStage Stage(string code, StageKind kind, decimal probability) =>
        PipelineStage.Create("HQ", code, new StageDetails(code, code, kind, 1, kind == StageKind.Won ? 100 : kind == StageKind.Lost ? 0 : probability));

    private static readonly PipelineStage New = Stage("NEW", StageKind.Open, 10);
    private static readonly PipelineStage Won = Stage("WON", StageKind.Won, 100);
    private static readonly PipelineStage Lost = Stage("LOST", StageKind.Lost, 0);

    private static Opportunity Deal() => Opportunity.Create("HQ", new OpportunityDetails("Printing press", null, "C-001", 1000m, "EGP", null, "ann", null), New, "ann", At);

    [Fact]
    public void ADealStartsWithNoQuotation()
    {
        var o = Deal();

        (o.QuotationState, o.QuotationCustomer, o.QuotationMessage, o.QuotationNumber, o.QuotationRequestedAt).ShouldBe((QuotationState.None, null, null, null, null));
    }

    [Fact]
    public void AskingRecordsTheCustomerAndTheTimeAndBumpsTheVersion()
    {
        var o = Deal();

        o.RequestQuotation(" c-001 ", At.AddDays(1));

        (o.QuotationState, o.QuotationCustomer, o.QuotationRequestedAt, o.Version).ShouldBe((QuotationState.Requested, "C-001", At.AddDays(1), 1));
    }

    [Fact]
    public void OnlyAnOpenDealCanAsk()
    {
        var won = Deal();
        won.MoveTo(Won, null, null, null, At);
        var lost = Deal();
        lost.MoveTo(Lost, "price", null, null, At);

        Should.Throw<DomainException>(() => won.RequestQuotation("C-001", At));
        Should.Throw<DomainException>(() => lost.RequestQuotation("C-001", At));
    }

    [Fact]
    public void ARequestUnderWayOrDoneCannotBeAskedAgainButARejectedOneCan()
    {
        var o = Deal();
        o.RequestQuotation("C-001", At);
        Should.Throw<DomainException>(() => o.RequestQuotation("C-001", At)).Message.ShouldContain("wait for Sales");

        o.QuotationAnswered(false, "There is no item PEN.");
        (o.QuotationState, o.QuotationMessage).ShouldBe((QuotationState.Rejected, "There is no item PEN."));
        o.RequestQuotation("C-001", At.AddHours(1));
        (o.QuotationState, o.QuotationMessage).ShouldBe((QuotationState.Requested, null));

        o.QuotationAnswered(true, null);
        Should.Throw<DomainException>(() => o.RequestQuotation("C-001", At)).Message.ShouldContain("already made");
    }

    [Fact]
    public void AnAnswerOnlyCountsWhileOneIsAwaitedAndAnEmptyReasonGetsAWord()
    {
        var o = Deal();
        o.QuotationAnswered(true, null).ShouldBeFalse();   // nothing asked
        o.RequestQuotation("C-001", At);

        o.QuotationAnswered(false, "  ").ShouldBeTrue();
        o.QuotationMessage.ShouldBe("Sales could not make the quotation.");
        o.QuotationAnswered(true, null).ShouldBeFalse();    // a second answer changes nothing
        o.QuotationState.ShouldBe(QuotationState.Rejected);
    }

    [Fact]
    public void ApprovalOfTheOrderIsKnownOnceWithTheQuotationNumber()
    {
        var o = Deal();
        o.QuotationOrderApproved("QT-2027-000001").ShouldBeFalse(); // nothing was asked

        o.RequestQuotation("C-001", At);
        o.QuotationAnswered(true, null);
        var version = o.Version;
        o.QuotationOrderApproved("QT-2027-000001").ShouldBeTrue();

        (o.QuotationState, o.QuotationNumber, o.Version).ShouldBe((QuotationState.OrderApproved, "QT-2027-000001", version + 1));
        o.QuotationOrderApproved("QT-2027-000001").ShouldBeFalse();
    }

    [Fact]
    public void ApprovalIsAcceptedEvenIfTheAnswerNeverCame()
    {
        var o = Deal();
        o.RequestQuotation("C-001", At);

        o.QuotationOrderApproved(null).ShouldBeTrue();

        o.QuotationState.ShouldBe(QuotationState.OrderApproved);
    }

    [Fact]
    public void ALeadRemembersTheCustomerMadeFromItOnce()
    {
        var lead = Lead.Create("HQ", new LeadDetails(LeadKind.Person, "Mona Adel", null, "web", null, null, "ann", null, []), At);

        lead.SetCustomer(" c-100 ");
        (lead.CustomerNumber, lead.Version).ShouldBe(("C-100", 1));
        lead.SetCustomer("C-100");                                          // the same again changes nothing
        lead.Version.ShouldBe(1);
        Should.Throw<DomainException>(() => lead.SetCustomer("C-200"));     // never another
        Should.Throw<DomainException>(() => Lead.Create("HQ", new LeadDetails(LeadKind.Person, "X", null, null, null, null, null, null, []), At).SetCustomer("bad code"));
    }
}
