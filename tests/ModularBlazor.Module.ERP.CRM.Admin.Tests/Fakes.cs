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
            [ { "code": "HQ", "nameEn": "Nile Press", "nameAr": "دار النيل", "baseCurrency": "EGP" } ]
            """,
        ["/api/erp-crm/setup/HQ/stages"] = """
            [ { "companyCode": "HQ", "code": "NEW", "nameEn": "New", "nameAr": "جديدة", "kind": "open", "order": 1, "probability": 10, "isActive": true, "version": 0 },
              { "companyCode": "HQ", "code": "WON", "nameEn": "Won", "nameAr": "مكسوبة", "kind": "won", "order": 2, "probability": 100, "isActive": true, "version": 2 },
              { "companyCode": "HQ", "code": "LOST", "nameEn": "Lost", "nameAr": "خاسرة", "kind": "lost", "order": 4, "probability": 0, "isActive": true, "version": 0 },
              { "companyCode": "HQ", "code": "OLD", "nameEn": "Old", "nameAr": "قديمة", "kind": "open", "order": 3, "probability": 20.5, "isActive": false, "version": 1 } ]
            """,
        ["/api/erp-crm/setup/HQ/stages/NEW"] = """{ "companyCode": "HQ", "code": "NEW", "nameEn": "Fresh", "nameAr": "جديدة", "kind": "open", "order": 1, "probability": 15, "isActive": true, "version": 1 }""",
        ["/api/erp-crm/setup/HQ/lost-reasons"] = """
            [ { "companyCode": "HQ", "code": "PRICE", "nameEn": "Price too high", "nameAr": "السعر مرتفع", "isActive": true, "version": 0 } ]
            """,
        ["/api/erp-crm/setup/HQ/lost-reasons/PRICE"] = """{ "companyCode": "HQ", "code": "PRICE", "nameEn": "Price", "nameAr": "السعر", "isActive": true, "version": 1 }""",
        ["/api/erp-crm/activities/HQ"] = """
            { "items": [ { "id": 5, "number": "A-000005", "companyCode": "HQ", "kind": "call", "subject": "Call back", "dueDate": "2027-02-27", "leadId": 7, "about": "L-000007", "owner": "ann", "isDone": false, "isOverdue": true,
                            "createdAt": "2027-02-20T09:00:00+00:00", "version": 0 },
                         { "id": 6, "number": "A-000006", "companyCode": "HQ", "kind": "note", "subject": "Met at the fair", "opportunityId": 3, "about": "O-000003", "isDone": true, "isOverdue": false,
                            "doneAt": "2027-02-21T09:00:00+00:00", "createdAt": "2027-02-21T09:00:00+00:00", "version": 0 } ],
              "total": 2, "overdue": 1 }
            """,
        ["/api/erp-crm/activities/HQ/5"] = """
            { "id": 5, "number": "A-000005", "companyCode": "HQ", "kind": "call", "subject": "Call back", "notes": "about the offer", "dueDate": "2027-02-27", "leadId": 7, "about": "L-000007", "owner": "ann",
              "isDone": false, "isOverdue": true, "createdAt": "2027-02-20T09:00:00+00:00", "version": 2 }
            """,
        ["/api/erp-crm/activities/HQ/5/done"] = """
            { "id": 5, "number": "A-000005", "companyCode": "HQ", "kind": "call", "subject": "Call back", "dueDate": "2027-02-27", "leadId": 7, "about": "L-000007", "owner": "ann",
              "isDone": true, "isOverdue": false, "doneAt": "2027-03-01T09:00:00+00:00", "createdAt": "2027-02-20T09:00:00+00:00", "version": 3 }
            """,
        ["/api/erp-crm/activities/HQ/6"] = """
            { "id": 6, "number": "A-000006", "companyCode": "HQ", "kind": "note", "subject": "Met at the fair", "opportunityId": 3, "about": "O-000003", "isDone": true, "isOverdue": false,
              "doneAt": "2027-02-21T09:00:00+00:00", "createdAt": "2027-02-21T09:00:00+00:00", "version": 0 }
            """,
        ["/api/erp-crm/opportunities/HQ"] = """
            { "items": [ { "id": 3, "number": "O-000003", "title": "Printing press", "leadId": 7, "amount": 100000, "currency": "EGP", "weighted": 10000, "expectedClose": "2027-06-30", "stageCode": "NEW", "stageKind": "open", "owner": "ann" },
                         { "id": 4, "number": "O-000004", "title": "Paper supply", "customerNumber": "C-001", "amount": 5000.5, "currency": "USD", "weighted": 5000.5, "stageCode": "WON", "stageKind": "won" } ],
              "total": 2 }
            """,
        ["/api/erp-crm/opportunities/HQ/3"] = """
            { "id": 3, "number": "O-000003", "companyCode": "HQ", "title": "Printing press", "leadId": 7, "leadName": "Mona Adel", "amount": 100000, "currency": "EGP", "probability": 10, "weighted": 10000,
              "expectedClose": "2027-06-30", "stageCode": "NEW", "stageKind": "open", "owner": "ann", "notes": "Needs two machines", "quotationState": "none", "createdAt": "2027-03-01T09:00:00+00:00",
              "moves": [ { "toStage": "NEW", "at": "2027-03-01T09:00:00+00:00", "by": "ann" } ], "version": 1 }
            """,
        ["/api/erp-crm/opportunities/HQ/3/move"] = """
            { "id": 3, "number": "O-000003", "companyCode": "HQ", "title": "Printing press", "leadId": 7, "amount": 100000, "currency": "EGP", "probability": 0, "weighted": 0, "stageCode": "LOST", "stageKind": "lost",
              "lostReasonCode": "PRICE", "quotationState": "none", "createdAt": "2027-03-01T09:00:00+00:00", "closedAt": "2027-03-05T09:00:00+00:00",
              "moves": [ { "toStage": "NEW", "at": "2027-03-01T09:00:00+00:00" }, { "fromStage": "NEW", "toStage": "LOST", "at": "2027-03-05T09:00:00+00:00", "by": "ann" } ], "version": 2 }
            """,
        ["/api/erp-crm/pipeline/HQ"] = """
            { "companyCode": "HQ", "currency": "EGP", "stages": [
                { "code": "NEW", "nameEn": "New", "nameAr": "جديدة", "kind": "open", "order": 1, "deals": 2, "amount": 1500, "weighted": 150 },
                { "code": "WON", "nameEn": "Won", "nameAr": "رابحة", "kind": "won", "order": 3, "deals": 1, "amount": 700, "weighted": 0 } ],
              "forecast": [ { "month": "2027-04", "deals": 2, "amount": 1500, "weighted": 150 }, { "month": "", "deals": 0, "amount": 0, "weighted": 0 } ],
              "openDeals": 2, "openAmount": 1500, "openWeighted": 150, "pastExpectedClose": 1,
              "winRate": { "won": 1, "lost": 1, "wonAmount": 700, "lostAmount": 300, "rateByCount": 50, "rateByAmount": 70 }, "overdueActivities": 2, "otherCurrency": 1 }
            """,
        ["/api/erp-crm/pipeline/HQ/export"] = """{ "fileName": "pipeline-HQ.xlsx", "content": "UEs=" }""",
        ["/api/erp-crm/opportunities/HQ/3/quotation"] = """
            { "id": 3, "number": "O-000003", "companyCode": "HQ", "title": "Printing press", "leadId": 7, "amount": 100000, "currency": "EGP", "probability": 10, "weighted": 10000, "stageCode": "NEW", "stageKind": "open",
              "quotationState": "requested", "quotationCustomer": "C-100", "createdAt": "2027-03-01T09:00:00+00:00", "moves": [], "version": 2 }
            """,
        ["/api/erp-crm/opportunities/HQ/10"] = """
            { "id": 10, "number": "O-000010", "companyCode": "HQ", "title": "Paper supply", "customerNumber": "C-001", "amount": 5000, "currency": "EGP", "probability": 10, "weighted": 500, "stageCode": "NEW", "stageKind": "open",
              "quotationState": "none", "createdAt": "2027-03-01T09:00:00+00:00", "moves": [], "version": 4 }
            """,
        ["/api/erp-crm/opportunities/HQ/11"] = """
            { "id": 11, "number": "O-000011", "companyCode": "HQ", "title": "Ink", "customerNumber": "C-001", "amount": 100, "currency": "EGP", "probability": 10, "weighted": 10, "stageCode": "NEW", "stageKind": "open",
              "quotationState": "rejected", "quotationMessage": "There is no item PEN.", "createdAt": "2027-03-01T09:00:00+00:00", "moves": [], "version": 5 }
            """,
        ["/api/erp-crm/opportunities/HQ/12"] = """
            { "id": 12, "number": "O-000012", "companyCode": "HQ", "title": "Toner", "leadId": 7, "leadCustomerNumber": "C-100", "amount": 100, "currency": "EGP", "probability": 100, "weighted": 100, "stageCode": "WON", "stageKind": "won",
              "quotationState": "orderapproved", "quotationNumber": "QT-2027-000001", "quotationCustomer": "C-100", "createdAt": "2027-03-01T09:00:00+00:00", "moves": [], "version": 6 }
            """,
        ["/api/erp-crm/opportunities/HQ/13"] = """
            { "id": 13, "number": "O-000013", "companyCode": "HQ", "title": "Repeat", "leadId": 7, "leadCustomerNumber": "C-100", "amount": 100, "currency": "EGP", "probability": 10, "weighted": 10, "stageCode": "NEW", "stageKind": "open",
              "quotationState": "none", "createdAt": "2027-03-01T09:00:00+00:00", "moves": [], "version": 1 }
            """,
        ["/api/erp-crm/opportunities/HQ/4"] = """
            { "id": 4, "number": "O-000004", "companyCode": "HQ", "title": "Paper supply", "customerNumber": "C-001", "amount": 5000.5, "currency": "USD", "probability": 100, "weighted": 5000.5,
              "stageCode": "WON", "stageKind": "won", "quotationState": "none", "createdAt": "2027-03-01T09:00:00+00:00", "moves": [], "version": 3 }
            """,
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
        var created = request.Method == HttpMethod.Post && (path.EndsWith("/stages", StringComparison.Ordinal) || path.EndsWith("/lost-reasons", StringComparison.Ordinal) || path == "/api/erp-crm/leads/HQ" || path == "/api/erp-crm/opportunities/HQ" || path == "/api/erp-crm/activities/HQ");
        // A create answers the new record, not the list the same path gives on GET.
        if (created)
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Created)
            {
                Content = new StringContent(path.EndsWith("/activities/HQ", StringComparison.Ordinal)
                    ? """{ "id": 9, "number": "A-000009", "companyCode": "HQ", "kind": "task", "subject": "Send offer", "dueDate": "2027-03-10", "leadId": 7, "about": "L-000007", "isDone": false, "isOverdue": false, "createdAt": "2027-03-04T09:00:00+00:00", "version": 0 }"""
                    : path.EndsWith("/opportunities/HQ", StringComparison.Ordinal)
                    ? """{ "id": 9, "number": "O-000009", "companyCode": "HQ", "title": "New deal", "customerNumber": "C-777", "amount": 250, "currency": "EGP", "probability": 10, "weighted": 25, "stageCode": "NEW", "stageKind": "open", "createdAt": "2027-03-04T09:00:00+00:00", "moves": [], "version": 0 }"""
                    : path.EndsWith("/leads/HQ", StringComparison.Ordinal)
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
