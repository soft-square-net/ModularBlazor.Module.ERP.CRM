using System.IO.Compression;
using ModularBlazor.Module.ERP.CRM.Core.OpportunityAggregate;
using ModularBlazor.Module.ERP.CRM.Core.StageAggregate;
using ModularBlazor.Module.ERP.CRM.UseCases.Pipeline;

namespace ModularBlazor.Module.ERP.CRM.UnitTests;

public sealed class PipelineFigures
{
    private static readonly DateTimeOffset At = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2027, 3, 15);

    private static PipelineStage Stage(string code, StageKind kind, int order, decimal probability) =>
        PipelineStage.Create("HQ", code, new StageDetails(code + " en", code + " ar", kind, order, probability));

    private static readonly PipelineStage New = Stage("NEW", StageKind.Open, 1, 10);
    private static readonly PipelineStage Prop = Stage("PROP", StageKind.Open, 2, 50);
    private static readonly PipelineStage Won = Stage("WON", StageKind.Won, 3, 100);
    private static readonly PipelineStage Lost = Stage("LOST", StageKind.Lost, 4, 0);
    private static readonly IReadOnlyList<PipelineStage> Stages = [Won, New, Lost, Prop];

    private static Opportunity Deal(PipelineStage stage, decimal amount, string? close = null, string currency = "EGP", string owner = "ann", DateTimeOffset? closedAt = null)
    {
        var o = Opportunity.Create("HQ", new OpportunityDetails("Deal", null, "C-001", amount, currency, close is null ? null : DateOnly.Parse(close), owner, null), New, owner, At);
        if (stage.Code != "NEW") o.MoveTo(stage, stage.Kind == StageKind.Lost ? "PRICE" : null, null, owner, closedAt ?? At);
        return o;
    }

    private static PipelineDto Report(IReadOnlyList<Opportunity> deals, DateOnly? from = null, DateOnly? to = null, int overdue = 0) =>
        PipelineReport.Build("HQ", "EGP", null, from, to, deals, Stages, overdue, Today);

    [Fact]
    public void StagesComeInOrderWithTheirDealsAmountsAndWeightedOpenOnes()
    {
        var report = Report([Deal(New, 1000m), Deal(New, 500m), Deal(Prop, 2000m), Deal(Won, 700m)]);

        report.Stages.Select(s => s.Code).ShouldBe(["NEW", "PROP", "WON", "LOST"]);
        var (n, p, w, l) = (report.Stages[0], report.Stages[1], report.Stages[2], report.Stages[3]);
        (n.Deals, n.Amount, n.Weighted, n.Kind).ShouldBe((2, 1500m, 150m, "open"));
        (p.Deals, p.Amount, p.Weighted).ShouldBe((1, 2000m, 1000m));
        (w.Deals, w.Amount, w.Weighted, w.Kind).ShouldBe((1, 700m, 0m, "won"));
        (l.Deals, l.Amount).ShouldBe((0, 0m));
    }

    [Fact]
    public void OpenTotalsCountOnlyOpenDeals()
    {
        var report = Report([Deal(New, 1000m), Deal(Prop, 2000m), Deal(Won, 700m), Deal(Lost, 300m)]);

        (report.OpenDeals, report.OpenAmount, report.OpenWeighted).ShouldBe((2, 3000m, 1100m));
    }

    [Fact]
    public void TheForecastGroupsOpenDealsByExpectedMonthWithUndatedLast()
    {
        var report = Report([Deal(New, 1000m, "2027-05-02"), Deal(Prop, 2000m, "2027-03-30"), Deal(Prop, 400m, "2027-05-31"), Deal(New, 50m), Deal(Won, 9m, "2027-03-01")]);

        report.Forecast.Select(m => (m.Month, m.Deals, m.Amount, m.Weighted)).ShouldBe(
            [("2027-03", 1, 2000m, 1000m), ("2027-05", 2, 1400m, 300m), ("", 1, 50m, 5m)]);
    }

    [Fact]
    public void OpenDealsPastTheirExpectedDayAreCounted()
    {
        var report = Report([Deal(New, 1m, "2027-03-14"), Deal(New, 1m, "2027-03-15"), Deal(New, 1m), Deal(Won, 1m, "2027-01-01")]);

        report.PastExpectedClose.ShouldBe(1);
    }

    [Fact]
    public void TheWinRateIsWonOverWonAndLostByCountAndByAmount()
    {
        var report = Report([Deal(Won, 900m), Deal(Won, 100m), Deal(Lost, 1000m), Deal(Lost, 3000m)]);

        var rate = report.WinRate;
        (rate.Won, rate.Lost, rate.WonAmount, rate.LostAmount, rate.RateByCount, rate.RateByAmount).ShouldBe((2, 2, 1000m, 4000m, 50.0m, 20.0m));
    }

    [Fact]
    public void WithNothingClosedTheRatesAreEmptyNotZero()
    {
        var rate = Report([Deal(New, 10m)]).WinRate;

        (rate.RateByCount, rate.RateByAmount).ShouldBe((null, null));
    }

    [Fact]
    public void ThePeriodFiltersClosedDealsByTheirClosingDayAndLeavesOpenOnesAlone()
    {
        var deals = new[]
        {
            Deal(Won, 100m, closedAt: new DateTimeOffset(2027, 1, 31, 23, 0, 0, TimeSpan.Zero)),
            Deal(Won, 200m, closedAt: new DateTimeOffset(2027, 2, 1, 0, 0, 0, TimeSpan.Zero)),
            Deal(Lost, 300m, closedAt: new DateTimeOffset(2027, 2, 28, 23, 59, 0, TimeSpan.Zero)),
            Deal(Lost, 400m, closedAt: new DateTimeOffset(2027, 3, 1, 0, 0, 0, TimeSpan.Zero)),
            Deal(New, 50m)
        };

        var report = Report(deals, new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 28));

        (report.WinRate.Won, report.WinRate.Lost, report.WinRate.WonAmount, report.WinRate.LostAmount).ShouldBe((1, 1, 200m, 300m));
        (report.Stages.Single(s => s.Code == "WON").Deals, report.Stages.Single(s => s.Code == "LOST").Deals, report.OpenDeals).ShouldBe((1, 1, 1));
        (report.From, report.To).ShouldBe((new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 28)));
    }

    [Fact]
    public void DealsInAnotherCurrencyAreLeftOutAndCounted()
    {
        var report = Report([Deal(New, 1000m), Deal(New, 9999m, currency: "USD"), Deal(Won, 5000m, currency: "USD")]);

        (report.OtherCurrency, report.OpenDeals, report.OpenAmount, report.WinRate.Won, report.Currency).ShouldBe((2, 1, 1000m, 0, "EGP"));
    }

    [Fact]
    public void ADealInAStageThatIsGoneStillShowsUnderItsCode()
    {
        var gone = Stage("OLD", StageKind.Open, 9, 20);
        var report = PipelineReport.Build("HQ", "EGP", null, null, null, [Deal(gone, 400m)], [New, Won], 3, Today);

        report.Stages.Last().ShouldBe(new StageTotalDto("OLD", "OLD", "OLD", "open", int.MaxValue, 1, 400m, 80m));
        report.OverdueActivities.ShouldBe(3);
    }

    [Fact]
    public void TheWorkbookHasTheStagesTheForecastAndTheOpenDealsAsSheets()
    {
        var deals = new[] { Deal(New, 1000m, "2027-05-02"), Deal(Prop, 2000m) };
        var report = Report(deals);

        var file = PipelineExport.Build(report, deals, arabic: false);

        file.FileName.ShouldBe("pipeline-HQ.xlsx");
        using var zip = new ZipArchive(new MemoryStream(file.Content));
        var book = new StreamReader(zip.GetEntry("xl/workbook.xml")!.Open()).ReadToEnd();
        book.ShouldContain("name=\"Stages\"");
        book.ShouldContain("name=\"Forecast\"");
        book.ShouldContain("name=\"Open deals\"");
        var sheet3 = new StreamReader(zip.GetEntry("xl/worksheets/sheet3.xml")!.Open()).ReadToEnd();
        sheet3.ShouldContain("O-");
        sheet3.ShouldContain("2027-05-02");
        PipelineExport.Build(report, deals, arabic: true).Content.Length.ShouldBeGreaterThan(0);
    }
}
