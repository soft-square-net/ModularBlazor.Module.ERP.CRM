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

    /// <summary>The query string of each request, in order.</summary>
    public List<string> Queries { get; } = [];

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
        ["/api/erp-crm/leads/HQ"] = """
            { "items": [ { "id": 7, "number": "L-000007", "companyCode": "HQ", "kind": "person", "name": "Mona Adel", "organizationName": "Nile Press", "source": "web", "owner": "ann", "status": "new", "createdAt": "2027-03-01T09:00:00+00:00" },
                         { "id": 8, "number": "L-000008", "companyCode": "HQ", "kind": "company", "name": "Delta Trading", "source": "referral", "owner": "bob", "status": "disqualified", "createdAt": "2027-03-02T09:00:00+00:00" } ],
              "total": 2 }
            """,
        ["/api/erp-crm/leads/HQ/7"] = """
            { "id": 7, "number": "L-000007", "companyCode": "HQ", "kind": "person", "name": "Mona Adel", "organizationName": "Nile Press", "source": "web", "phone": "01001234567", "email": "mona@example.com",
              "owner": "ann", "notes": "Met at the fair", "status": "new", "createdAt": "2027-03-01T09:00:00+00:00", "statusChangedAt": "2027-03-01T09:00:00+00:00",
              "contacts": [ { "name": "Omar Said", "title": "CEO", "phone": "01007654321", "email": "omar@example.com", "isPrimary": true } ], "version": 2 }
            """,
        ["/api/erp-crm/leads/HQ/7/status"] = """
            { "id": 7, "number": "L-000007", "companyCode": "HQ", "kind": "person", "name": "Mona Adel", "owner": "ann", "status": "contacted", "createdAt": "2027-03-01T09:00:00+00:00",
              "statusChangedAt": "2027-03-02T09:00:00+00:00", "contacts": [], "version": 3 }
            """,
        ["/api/erp-crm/leads/HQ/8"] = """
            { "id": 8, "number": "L-000008", "companyCode": "HQ", "kind": "company", "name": "Delta Trading", "source": "referral", "owner": "bob", "status": "disqualified",
              "disqualifiedReason": "No budget this year", "createdAt": "2027-03-02T09:00:00+00:00", "statusChangedAt": "2027-03-03T09:00:00+00:00", "contacts": [], "version": 4 }
            """,
        ["/api/erp-crm/setup/HQ/defaults"] = """
            { "stages": [ { "companyCode": "HQ", "code": "NEW", "nameEn": "New", "nameAr": "جديدة", "kind": "open", "order": 1, "probability": 10, "isActive": true, "version": 0 } ],
               "lostReasons": [ { "companyCode": "HQ", "code": "OTHER", "nameEn": "Other", "nameAr": "أخرى", "isActive": true, "version": 0 } ] }
            """,
    };

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath.TrimEnd('/');
        Calls.Add((request.Method.Method, path));
        Queries.Add(request.RequestUri.Query);
        if (request.Content is not null) BodyOf[path] = request.Content.ReadAsStringAsync(cancellationToken).GetAwaiter().GetResult();
        var created = request.Method == HttpMethod.Post && (path.EndsWith("/stages", StringComparison.Ordinal) || path.EndsWith("/lost-reasons", StringComparison.Ordinal) || path == "/api/erp-crm/leads/HQ");
        // A create answers the new record, not the list the same path gives on GET.
        if (created)
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = new StringContent(path.EndsWith("/leads/HQ", StringComparison.Ordinal)
                    ? """{ "id": 9, "number": "L-000009", "companyCode": "HQ", "kind": "person", "name": "New One", "owner": "ann", "status": "new", "createdAt": "2027-03-04T09:00:00+00:00", "statusChangedAt": "2027-03-04T09:00:00+00:00", "contacts": [], "version": 0 }"""
                    : path.EndsWith("/stages", StringComparison.Ordinal)
                    ? """{ "companyCode": "HQ", "code": "NEW2", "nameEn": "N", "nameAr": "N", "kind": "open", "order": 4, "probability": 60, "isActive": true, "version": 0 }"""
                    : """{ "companyCode": "HQ", "code": "NEW2", "nameEn": "N", "nameAr": "N", "isActive": true, "version": 0 }""", Encoding.UTF8, "application/json")
            });
        return Task.FromResult(Answers.TryGetValue(path, out var json)
            ? new HttpResponseMessage(created ? HttpStatusCode.Created : HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") }
            : new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}
