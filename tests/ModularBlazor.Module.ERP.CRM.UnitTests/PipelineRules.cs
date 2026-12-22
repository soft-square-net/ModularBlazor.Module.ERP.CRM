using ModularBlazor.Module.ERP.CRM.Core;
using ModularBlazor.Module.ERP.CRM.Core.StageAggregate;
using ModularBlazor.Module.ERP.CRM.UseCases.Setup;

namespace ModularBlazor.Module.ERP.CRM.UnitTests;

public sealed class PipelineRules
{
    private static StageDetails Open(decimal probability = 25, int order = 2, string? en = "Qualified", string? ar = "مؤهلة") => new(en, ar, StageKind.Open, order, probability);

    [Fact]
    public void AStageKeepsItsDetailsAndCodesAreUpperCase()
    {
        var stage = PipelineStage.Create("hq", "qualified", Open());

        (stage.CompanyCode, stage.Code, stage.NameEn, stage.NameAr, stage.Order, stage.Probability, stage.IsActive, stage.Version).ShouldBe(("HQ", "QUALIFIED", "Qualified", "مؤهلة", 2, 25m, true, 0));
    }

    [Theory]
    [InlineData(StageKind.Won, 40, 100)]   // a won stage is always 100
    [InlineData(StageKind.Lost, 40, 0)]    // a lost one always 0
    [InlineData(StageKind.Open, 40, 40)]
    public void WonAndLostFixTheChance(StageKind kind, decimal given, decimal kept) =>
        PipelineStage.Create("HQ", "S", new StageDetails("S", null, kind, 1, given)).Probability.ShouldBe(kept);

    [Theory]
    [InlineData(-1)]
    [InlineData(100.5)]
    [InlineData(10.123)]
    public void AnOpenStageNeedsAChanceFrom0To100WithTwoDecimals(double probability) =>
        Should.Throw<DomainException>(() => PipelineStage.Create("HQ", "S", Open((decimal)probability)));

    [Theory]
    [InlineData(0)]
    [InlineData(10000)]
    public void TheOrderIs1To9999(int order) => Should.Throw<DomainException>(() => PipelineStage.Create("HQ", "S", Open(order: order)));

    [Fact]
    public void OneNameIsEnoughAndTakesTheOtherLanguage()
    {
        var stage = PipelineStage.Create("HQ", "S", Open(en: null, ar: "مؤهلة"));

        (stage.NameEn, stage.NameAr).ShouldBe(("مؤهلة", "مؤهلة"));
        Should.Throw<DomainException>(() => PipelineStage.Create("HQ", "S", Open(en: " ", ar: null)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("has space")]
    [InlineData("عربي")]
    [InlineData("A-VERY-LONG-CODE-THAT-IS-TOO-LONG")]
    public void ACodeIsEnglishLettersDigitsAndHyphens(string code) => Should.Throw<DomainException>(() => PipelineStage.Create("HQ", code, Open()));

    [Fact]
    public void ChangingAStageBumpsItsVersionAndCanDeactivateIt()
    {
        var stage = PipelineStage.Create("HQ", "S", Open());

        stage.Update(new StageDetails("Qualified lead", "عميل مؤهل", StageKind.Open, 3, 30), isActive: false);

        (stage.NameEn, stage.Order, stage.Probability, stage.IsActive, stage.Version).ShouldBe(("Qualified lead", 3, 30m, false, 1));
    }

    [Fact]
    public void AReasonKeepsBothNamesAndIsDeactivatedNotDeleted()
    {
        var reason = LostReason.Create("hq", "price", "Price too high", "السعر مرتفع");
        reason.Update("Price", null, isActive: false);

        (reason.Code, reason.NameEn, reason.NameAr, reason.IsActive, reason.Version).ShouldBe(("PRICE", "Price", "Price", false, 1));
    }

    [Fact]
    public void TheDefaultPipelineHasOneWonAndOneLostStageWithRisingOrderAndChances()
    {
        var stages = DefaultPipeline.Stages;

        stages.Select(s => s.Details.Order).ShouldBe([1, 2, 3, 4, 5, 6]);
        stages.Count(s => s.Details.Kind == StageKind.Won).ShouldBe(1);
        stages.Count(s => s.Details.Kind == StageKind.Lost).ShouldBe(1);
        stages.Where(s => s.Details.Kind == StageKind.Open).Select(s => s.Details.Probability).ShouldBe([10m, 25m, 50m, 75m]);
        stages.Select(s => s.Code).Distinct().Count().ShouldBe(6);
        stages.Select(s => PipelineStage.Create("HQ", s.Code, s.Details)).Count().ShouldBe(6); // every default passes the rules
        DefaultPipeline.Reasons.Select(r => LostReason.Create("HQ", r.Code, r.NameEn, r.NameAr)).Count().ShouldBe(5);
    }
}
