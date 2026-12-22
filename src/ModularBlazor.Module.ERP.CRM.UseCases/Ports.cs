namespace ModularBlazor.Module.ERP.CRM.UseCases;

public sealed record CompanyInfo(string Code, string NameEn, string NameAr, string BaseCurrency, bool IsActive, int Version);

public interface ICompanyLookup
{
    /// <summary>Null: MasterData has no such company, or the caller may not see it.</summary>
    /// <exception cref="MasterDataUnavailableException">MasterData could not be asked.</exception>
    Task<CompanyInfo?> FindAsync(string code, CancellationToken ct);
}

/// <summary>A customer as MasterData holds it.</summary>
public sealed record CustomerInfo(string Code, string NameEn, string NameAr, bool IsCustomer, bool IsActive);

/// <summary>What a new customer is made from: a lead. <c>Country</c> is the two-letter code MasterData asks for.</summary>
public sealed record NewCustomer(string Code, string NameEn, string NameAr, string Country, string? Email, string? Phone);

/// <summary>MasterData's customers, asked and written to as the caller (its permissions decide who may do either).</summary>
public interface ICustomerService
{
    /// <summary>Null: there is no such party, or the caller may not see it.</summary>
    /// <exception cref="MasterDataUnavailableException">MasterData could not be asked.</exception>
    Task<CustomerInfo?> FindAsync(string code, CancellationToken ct);

    /// <summary>Makes a customer.</summary>
    /// <exception cref="MasterDataRefusedException">MasterData would not (the code is taken, a field is wrong, the caller may not).</exception>
    /// <exception cref="MasterDataUnavailableException">MasterData could not be asked.</exception>
    Task<CustomerInfo> CreateAsync(NewCustomer customer, CancellationToken ct);
}

public sealed class MasterDataRefusedException(string message) : Exception(message);

public sealed class MasterDataUnavailableException(string message, Exception? inner = null) : Exception(message, inner);

internal static class Stale
{
    public static string Message(string what) => $"{what} was changed by someone else; reload it and try again.";
}
