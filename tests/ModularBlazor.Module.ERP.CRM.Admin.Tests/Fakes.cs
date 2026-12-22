using System.Net;
using System.Text;
using Microsoft.Extensions.Localization;
using soft.square.net.ModularBlazor.Abstractions.MudTail;
using soft.square.net.ModularBlazor.Abstractions.Shell;
using soft.square.net.Share.All.Localization;

namespace ModularBlazor.Module.ERP.CRM.Admin.Tests;

/// <summary>What every component test registers: the module's texts through the platform's own localizer, a fake API.</summary>
public abstract class CrmTestContext : BunitContext
{
    protected FakeApi Api { get; } = new();

    protected CrmTestContext()
    {
        // The host's localizer: each assembly's embedded i18n/{culture}.json, keys are the English texts.
        Services.AddSingleton<IStringLocalizerFactory>(new EmbeddedJsonStringLocalizerFactory());
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(Api) { BaseAddress = new Uri("http://localhost/") });
        Services.AddSingleton(factory);
        Services.AddScoped<MudTailRuntime>();
        JSInterop.Mode = JSRuntimeMode.Loose;
        ComponentFactories.AddStub<PageHeader>();
    }

    /// <summary>Runs <paramref name="test"/> with the UI in <paramref name="culture"/>, as a user who chose that language.</summary>
    protected static void InCulture(string culture, Action test)
    {
        var before = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo(culture);
            test();
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }
}

/// <summary>The module's API, answered from memory; every call is recorded.</summary>
public sealed class FakeApi : HttpMessageHandler
{
    public List<(string Method, string Path)> Calls { get; } = [];

    /// <summary>The body sent to a path (the page may call again afterwards).</summary>
    public Dictionary<string, string> BodyOf { get; } = [];

    public Dictionary<string, string> Answers { get; } = new()
    {
        ["/api/erp-masterdata/companies"] = """
            [ { "code": "HQ", "nameEn": "Nile Press", "nameAr": "دار النيل" } ]
            """,
        ["/api/erp-crm/setup/HQ/stages"] = """
            [ { "companyCode": "HQ", "code": "NEW", "nameEn": "New", "nameAr": "جديدة", "kind": "open", "order": 1, "probability": 10, "isActive": true, "version": 0 },
              { "companyCode": "HQ", "code": "WON", "nameEn": "Won", "nameAr": "مكسوبة", "kind": "won", "order": 2, "probability": 100, "isActive": true, "version": 2 },
              { "companyCode": "HQ", "code": "OLD", "nameEn": "Old", "nameAr": "قديمة", "kind": "open", "order": 3, "probability": 20.5, "isActive": false, "version": 1 } ]
            """,
        ["/api/erp-crm/setup/HQ/stages/NEW"] = """{ "companyCode": "HQ", "code": "NEW", "nameEn": "Fresh", "nameAr": "جديدة", "kind": "open", "order": 1, "probability": 15, "isActive": true, "version": 1 }""",
        ["/api/erp-crm/setup/HQ/lost-reasons"] = """
            [ { "companyCode": "HQ", "code": "PRICE", "nameEn": "Price too high", "nameAr": "السعر مرتفع", "isActive": true, "version": 0 } ]
            """,
        ["/api/erp-crm/setup/HQ/lost-reasons/PRICE"] = """{ "companyCode": "HQ", "code": "PRICE", "nameEn": "Price", "nameAr": "السعر", "isActive": true, "version": 1 }""",
        ["/api/erp-crm/setup/HQ/defaults"] = """
            { "stages": [ { "companyCode": "HQ", "code": "NEW", "nameEn": "New", "nameAr": "جديدة", "kind": "open", "order": 1, "probability": 10, "isActive": true, "version": 0 } ],
               "lostReasons": [ { "companyCode": "HQ", "code": "OTHER", "nameEn": "Other", "nameAr": "أخرى", "isActive": true, "version": 0 } ] }
            """,
    };

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath.TrimEnd('/');
        Calls.Add((request.Method.Method, path));
        if (request.Content is not null) BodyOf[path] = request.Content.ReadAsStringAsync(cancellationToken).GetAwaiter().GetResult();
        var created = request.Method == HttpMethod.Post && (path.EndsWith("/stages", StringComparison.Ordinal) || path.EndsWith("/lost-reasons", StringComparison.Ordinal));
        // A create answers the new record, not the list the same path gives on GET.
        if (created)
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = new StringContent(path.EndsWith("/stages", StringComparison.Ordinal)
                    ? """{ "companyCode": "HQ", "code": "NEW2", "nameEn": "N", "nameAr": "N", "kind": "open", "order": 4, "probability": 60, "isActive": true, "version": 0 }"""
                    : """{ "companyCode": "HQ", "code": "NEW2", "nameEn": "N", "nameAr": "N", "isActive": true, "version": 0 }""", Encoding.UTF8, "application/json")
            });
        return Task.FromResult(Answers.TryGetValue(path, out var json)
            ? new HttpResponseMessage(created ? HttpStatusCode.Created : HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") }
            : new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}
