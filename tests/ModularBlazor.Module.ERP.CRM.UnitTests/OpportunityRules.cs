using ModularBlazor.Module.ERP.CRM.Core;
using ModularBlazor.Module.ERP.CRM.Core.OpportunityAggregate;
using ModularBlazor.Module.ERP.CRM.Core.StageAggregate;

namespace ModularBlazor.Module.ERP.CRM.UnitTests;

public sealed class OpportunityRules
{
    private static readonly DateTimeOffset At = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);

    private static PipelineStage Stage(string code, StageKind kind, decimal probability, bool active = true)
    {
        var s = PipelineStage.Create("HQ", code, new StageDetails(code, code, kind, 1, kind == StageKind.Won ? 100 : kind == StageKind.Lost ? 0 : probability));
        if (!active) s.Update(new StageDetails(code, code, kind, 1, kind == StageKind.Won ? 100 : kind == StageKind.Lost ? 0 : probability), false);
        return s;
    }

    private static readonly PipelineStage New = Stage("NEW", StageKind.Open, 10);
    private static readonly PipelineStage Proposal = Stage("PROPOSAL", StageKind.Open, 50);
    private static readonly PipelineStage Won = Stage("WON", StageKind.Won, 100);
    private static readonly PipelineStage Lost = Stage("LOST", StageKind.Lost, 0);

    private static OpportunityDetails Details(string? title = "Printing press", int? lead = 7, string? customer = null, decimal amount = 100_000m, string? currency = "egp", string? owner = "ann") =>
        new(title, lead, customer, amount, currency, new DateOnly(2027, 6, 30), owner, null);

    [Fact]
    public void ADealStartsInItsStageWithTheStagesChanceAndAFirstMove()
    {
        var o = Opportunity.Create("hq", Details(), New, "ann", At);

        (o.CompanyCode, o.Title, o.Currency, o.StageCode, o.StageKind, o.Probability, o.Weighted, o.Version, o.ClosedAt).ShouldBe(("HQ", "Printing press", "EGP", "NEW", StageKind.Open, 10m, 10_000m, 0, null));
        o.Key.ShouldNotBe(Guid.Empty);
        o.Moves.Select(m => (m.FromStage, m.ToStage, m.By)).ShouldBe([((string?)null, "NEW", (string?)"ann")]);
    }

    [Fact]
    public void TheWeightedAmountIsRoundedToTwoDecimals() =>
        Opportunity.Create("HQ", Details(amount: 333.33m), Stage("X", StageKind.Open, 33.33m), null, At).Weighted.ShouldBe(111.10m);

    [Fact]
    public void ItIsForExactlyOneOfALeadAndACustomer()
    {
        Should.Throw<DomainException>(() => Opportunity.Create("HQ", Details(lead: null, customer: null), New, null, At));
        Should.Throw<DomainException>(() => Opportunity.Create("HQ", Details(lead: 7, customer: "c-1"), New, null, At));
        var c = Opportunity.Create("HQ", Details(lead: null, customer: " c-001 "), New, null, At);
        (c.LeadId, c.CustomerNumber).ShouldBe((null, "C-001"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void ATitleIsNeeded(string? title) => Should.Throw<DomainException>(() => Opportunity.Create("HQ", Details(title: title), New, null, At));

    [Theory]
    [InlineData(-1)]
    [InlineData(1_000_000_000_000)]
    [InlineData(10.005)]
    public void TheAmountIsInRangeWithTwoDecimals(double amount) => Should.Throw<DomainException>(() => Opportunity.Create("HQ", Details(amount: (decimal)amount), New, null, At));

    [Theory]
    [InlineData("EG")]
    [InlineData("EGPP")]
    [InlineData("E1P")]
    [InlineData(" ")]
    public void ACurrencyIsThreeLetters(string currency) => Should.Throw<DomainException>(() => Opportunity.Create("HQ", Details(currency: currency), New, null, At));

    [Fact]
    public void ADealCannotStartInAStageThatIsNotInUse() => Should.Throw<DomainException>(() => Opportunity.Create("HQ", Details(), Stage("OLD", StageKind.Open, 5, active: false), null, At));

    [Fact]
    public void MovingKeepsEachStepAndTheChanceOfTheNewStage()
    {
        var o = Opportunity.Create("HQ", Details(), New, "ann", At);

        o.MoveTo(Proposal, null, " sent the offer ", "bob", At.AddDays(2));

        (o.StageCode, o.Probability, o.Weighted, o.Version, o.ClosedAt).ShouldBe(("PROPOSAL", 50m, 50_000m, 1, null));
        o.Moves.Select(m => (m.FromStage, m.ToStage, m.By, m.Note)).ShouldBe([(null, "NEW", "ann", null), ("NEW", "PROPOSAL", "bob", "sent the offer")]);
        Should.Throw<DomainException>(() => o.MoveTo(Proposal, null, null, null, At));                                   // already there
        Should.Throw<DomainException>(() => o.MoveTo(Stage("OLD", StageKind.Open, 5, active: false), null, null, null, At)); // not in use
    }

    [Fact]
    public void WinningClosesTheDealAndReopeningOpensItAgain()
    {
        var o = Opportunity.Create("HQ", Details(), New, null, At);

        o.MoveTo(Won, null, null, null, At.AddDays(5));
        (o.StageKind, o.Probability, o.Weighted, o.ClosedAt).ShouldBe((StageKind.Won, 100m, 100_000m, At.AddDays(5)));

        o.MoveTo(Proposal, null, "customer asked for changes", null, At.AddDays(6));
        (o.StageKind, o.ClosedAt, o.Moves.Count).ShouldBe((StageKind.Open, null, 3));
    }

    [Fact]
    public void ALostDealNeedsAReasonWhichReopeningClears()
    {
        var o = Opportunity.Create("HQ", Details(), New, null, At);

        Should.Throw<DomainException>(() => o.MoveTo(Lost, null, null, null, At));
        Should.Throw<DomainException>(() => o.MoveTo(Lost, "  ", null, null, At));
        o.Version.ShouldBe(0); // a refused move changes nothing
        o.Moves.Count.ShouldBe(1);

        o.MoveTo(Lost, "no-budget", null, null, At.AddDays(1));
        (o.LostReasonCode, o.Weighted, o.ClosedAt).ShouldBe(("NO-BUDGET", 0m, At.AddDays(1)));
        o.MoveTo(New, null, null, null, At.AddDays(2));
        o.LostReasonCode.ShouldBeNull();
    }

    [Fact]
    public void ChangingTheDetailsKeepsTheStageAndBumpsTheVersion()
    {
        var o = Opportunity.Create("HQ", Details(), Proposal, null, At);

        o.Update(Details(title: "Printing press, phase 2", amount: 80_000m));

        (o.Title, o.Amount, o.StageCode, o.Weighted, o.Version).ShouldBe(("Printing press, phase 2", 80_000m, "PROPOSAL", 40_000m, 1));
    }
}
