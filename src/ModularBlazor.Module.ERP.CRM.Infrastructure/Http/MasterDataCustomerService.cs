using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using soft.square.net.WebApi.Contracts.Tenancy;
using ModularBlazor.Module.ERP.CRM.UseCases;

namespace ModularBlazor.Module.ERP.CRM.Infrastructure.Http;

/// <summary>
/// <see cref="ICustomerService"/> over MasterData's API, through the gateway, as the caller: MasterData decides who may see a party and who may make one. A customer is made with
/// <c>POST parties</c>; an answer of 400 to 422 (or 409, the code is taken) becomes a <see cref="MasterDataRefusedException"/> with MasterData's own words.
/// </summary>
public sealed class MasterDataCustomerService(HttpClient http, IHttpContextAccessor accessor, ITenantContext tenant, IOptions<CrmOptions> options) : ICustomerService
{
    private sealed record PartyBody(string Code, string NameEn, string NameAr, bool IsCustomer, string Country);

    public async Task<CustomerInfo?> FindAsync(string code, CancellationToken ct)
    {
        using var request = Build(HttpMethod.Get, $"api/erp-masterdata/parties/{Uri.EscapeDataString(code)}");
        using var response = await SendAsync(request, ct);
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Forbidden) return null;
        return await ReadAsync(response, ct);
    }

    public async Task<CustomerInfo> CreateAsync(NewCustomer customer, CancellationToken ct)
    {
        using var request = Build(HttpMethod.Post, "api/erp-masterdata/parties");
        var details = new
        {
            nameEn = customer.NameEn, nameAr = customer.NameAr, isCustomer = true, isSupplier = false, country = customer.Country, email = customer.Email, phone = customer.Phone
        };
        request.Content = JsonContent.Create(new { code = customer.Code, details });
        using var response = await SendAsync(request, ct);
        if ((int)response.StatusCode is >= 400 and < 500 && response.StatusCode is not (HttpStatusCode.Unauthorized or HttpStatusCode.TooManyRequests))
            throw new MasterDataRefusedException(await ProblemAsync(response, ct));
        return await ReadAsync(response, ct) ?? throw new MasterDataUnavailableException("MasterData answered without the customer.");
    }

    private HttpRequestMessage Build(HttpMethod method, string path)
    {
        if (!Uri.TryCreate(options.Value.ApiBaseUrl, UriKind.Absolute, out var gateway) || gateway.Scheme is not ("http" or "https"))
            throw new MasterDataUnavailableException("Crm:ApiBaseUrl is not set to an http(s) address");
        var request = new HttpRequestMessage(method, $"{gateway.ToString().TrimEnd('/')}/{path}");
        var incoming = accessor.HttpContext?.Request.Headers;
        if (incoming?.Authorization.ToString() is { Length: > 0 } authorization) request.Headers.TryAddWithoutValidation("Authorization", authorization);
        var tenantId = incoming?[TenancyNames.Header].ToString() is { Length: > 0 } header ? header : tenant.TenantId;
        if (tenantId is not null) request.Headers.TryAddWithoutValidation(TenancyNames.Header, tenantId);
        return request;
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        try
        {
            return await http.SendAsync(request, ct);
        }
        catch (Exception e) when (e is HttpRequestException || (e is TaskCanceledException && !ct.IsCancellationRequested))
        {
            throw new MasterDataUnavailableException($"MasterData could not be reached: {e.Message}", e);
        }
    }

    private static async Task<CustomerInfo?> ReadAsync(HttpResponseMessage response, CancellationToken ct)
    {
        if (!response.IsSuccessStatusCode) throw new MasterDataUnavailableException($"MasterData answered {(int)response.StatusCode}.");
        try
        {
            return await response.Content.ReadFromJsonAsync<CustomerInfo>(ct);
        }
        catch (Exception e) when (e is JsonException or NotSupportedException)
        {
            throw new MasterDataUnavailableException("MasterData's answer could not be read.", e);
        }
    }

    /// <summary>MasterData's problem details: the first field message or the title or detail.</summary>
    private static async Task<string> ProblemAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            var root = doc.RootElement;
            if (root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
                foreach (var field in errors.EnumerateObject())
                    if (field.Value.ValueKind == JsonValueKind.Array && field.Value.GetArrayLength() > 0) return field.Value[0].GetString() ?? "MasterData refused the customer.";
            foreach (var name in new[] { "detail", "title" })
                if (root.TryGetProperty(name, out var text) && text.ValueKind == JsonValueKind.String && text.GetString() is { Length: > 0 } message) return message;
        }
        catch (JsonException) { }
        return $"MasterData refused the customer ({(int)response.StatusCode}).";
    }
}
