namespace ModularBlazor.Module.ERP.CRM.Core.StageAggregate;

public enum StageKind
{
    /// <summary>An opportunity still being worked.</summary>
    Open = 0,

    /// <summary>The deal was won (the probability is 100).</summary>
    Won = 1,

    /// <summary>The deal was lost (the probability is 0); a lost reason is given.</summary>
    Lost = 2
}

/// <summary>What is typed on the stage form. <c>Probability</c> is a percent; a won stage is always 100 and a lost one 0.</summary>
public sealed record StageDetails(string? NameEn, string? NameAr, StageKind Kind, int Order, decimal Probability);

/// <summary>
/// A step of a company's sales pipeline. Each company defines its own (name in Arabic and English, order, the chance of winning at that step, and whether the step
/// means won or lost). A stage is deactivated, never deleted: opportunities (C3) keep their history in it.
/// </summary>
public sealed class PipelineStage : AggregateRoot<int>, ITenantOwned
{
    public const int MaxOrder = 9999;

    private PipelineStage() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string Code { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";
    public StageKind Kind { get; private set; }
    public int Order { get; private set; }
    public decimal Probability { get; private set; }
    public bool IsActive { get; private set; }
    public int Version { get; private set; }

    public static PipelineStage Create(string companyCode, string code, StageDetails details)
    {
        var stage = new PipelineStage { CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength), Code = Rules.Code(code), IsActive = true };
        stage.Set(details);
        return stage;
    }

    public void Update(StageDetails details, bool isActive)
    {
        Set(details);
        IsActive = isActive;
        Version++;
    }

    private void Set(StageDetails d)
    {
        var (en, ar) = Rules.Names(d.NameEn, d.NameAr);
        if (d.Order is < 1 or > MaxOrder) throw new DomainException($"The order is 1 to {MaxOrder}.");
        var probability = d.Kind switch
        {
            StageKind.Won => 100m,
            StageKind.Lost => 0m,
            _ => d.Probability is >= 0 and <= 100 && d.Probability == decimal.Round(d.Probability, 2)
                ? d.Probability
                : throw new DomainException("The chance of winning is a percentage from 0 to 100 with at most two decimals.")
        };
        (NameEn, NameAr, Kind, Order, Probability) = (en, ar, d.Kind, d.Order, probability);
    }
}

public sealed class StagesOfCompanySpec : Specification<PipelineStage>
{
    public StagesOfCompanySpec(string company) => Query.Where(s => s.CompanyCode == company).OrderBy(s => s.Order).ThenBy(s => s.Code);
}

public sealed class StageByCodeSpec : SingleResultSpecification<PipelineStage>
{
    public StageByCodeSpec(string company, string code) => Query.Where(s => s.CompanyCode == company && s.Code == code);
}
