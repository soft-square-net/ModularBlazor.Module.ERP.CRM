namespace ModularBlazor.Module.ERP.CRM.Core.StageAggregate;

/// <summary>Why a deal was lost (price, a competitor, no budget): a short list per company, so lost deals can be counted by reason.</summary>
public sealed class LostReason : AggregateRoot<int>, ITenantOwned
{
    private LostReason() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string Code { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";
    public bool IsActive { get; private set; }
    public int Version { get; private set; }

    public static LostReason Create(string companyCode, string code, string? nameEn, string? nameAr)
    {
        var (en, ar) = Rules.Names(nameEn, nameAr);
        return new LostReason { CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength), Code = Rules.Code(code), NameEn = en, NameAr = ar, IsActive = true };
    }

    public void Update(string? nameEn, string? nameAr, bool isActive)
    {
        (NameEn, NameAr) = Rules.Names(nameEn, nameAr);
        IsActive = isActive;
        Version++;
    }
}

public sealed class LostReasonsOfCompanySpec : Specification<LostReason>
{
    public LostReasonsOfCompanySpec(string company) => Query.Where(r => r.CompanyCode == company).OrderBy(r => r.Code);
}

public sealed class LostReasonByCodeSpec : SingleResultSpecification<LostReason>
{
    public LostReasonByCodeSpec(string company, string code) => Query.Where(r => r.CompanyCode == company && r.Code == code);
}
