using ModularBlazor.Module.ERP.CRM.Core.ActivityAggregate;
using ModularBlazor.Module.ERP.CRM.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.CRM.Core.OpportunityAggregate;
using ModularBlazor.Module.ERP.CRM.Core.StageAggregate;
using ModularBlazor.Module.ERP.CRM.UseCases.Activities;
using ModularBlazor.Module.ERP.CRM.UseCases.Companies;
using ModularBlazor.Module.ERP.CRM.UseCases.Opportunities;
using ModularBlazor.Module.ERP.CRM.UseCases.Setup;

namespace ModularBlazor.Module.ERP.CRM.UseCases.Pipeline;

/// <summary>One stage of the pipeline: how many deals sit in it and what they are worth. Open stages also carry the weighted amount (amount x the deal's probability).</summary>
public sealed record StageTotalDto(string Code, string NameEn, string NameAr, string Kind, int Order, int Deals, decimal Amount, decimal Weighted);

/// <summary>Open deals expected to close in one month. <c>Month</c> is "2027-03"; a deal with no expected date is in the row with an empty month.</summary>
public sealed record ForecastMonthDto(string Month, int Deals, decimal Amount, decimal Weighted);

/// <summary>Won and lost deals closed in the period, and the share won (by count and by amount, in percent).</summary>
public sealed record WinRateDto(int Won, int Lost, decimal WonAmount, decimal LostAmount, decimal? RateByCount, decimal? RateByAmount);

/// <summary>
/// The company's pipeline in its currency. Deals in another currency are left out of every figure and only counted in <c>OtherCurrency</c> (this module does not convert).
/// <c>PastExpectedClose</c> counts open deals whose expected close day has gone by; <c>OverdueActivities</c> is the owner's (or everyone's) open activities past their day.
/// </summary>
public sealed record PipelineDto(
    string CompanyCode, string Currency, string? Owner, DateOnly? From, DateOnly? To, IReadOnlyList<StageTotalDto> Stages, IReadOnlyList<ForecastMonthDto> Forecast,
    int OpenDeals, decimal OpenAmount, decimal OpenWeighted, int PastExpectedClose, WinRateDto WinRate, int OverdueActivities, int OtherCurrency);

/// <summary>The figures of a pipeline from deals, stages and a day. Pure, so it is tested without a database.</summary>
public static class PipelineReport
{
    public static PipelineDto Build(
        string company, string currency, string? owner, DateOnly? from, DateOnly? to, IReadOnlyList<Opportunity> deals, IReadOnlyList<PipelineStage> stages, int overdueActivities, DateOnly today)
    {
        var mine = deals.Where(d => string.Equals(d.Currency, currency, StringComparison.OrdinalIgnoreCase)).ToList();
        var other = deals.Count - mine.Count;

        // A stage that was removed or deactivated still holds its deals: they show under its code.
        var totals = new List<StageTotalDto>();
        foreach (var s in stages.OrderBy(s => s.Order).ThenBy(s => s.Code))
        {
            var inStage = mine.Where(d => d.StageCode == s.Code && InPeriod(d, s.Kind, from, to)).ToList();
            totals.Add(new(s.Code, s.NameEn, s.NameAr, StageWords.Name(s.Kind), s.Order, inStage.Count, inStage.Sum(d => d.Amount), s.Kind == StageKind.Open ? inStage.Sum(d => d.Weighted) : 0m));
        }
        foreach (var group in mine.Where(d => stages.All(s => s.Code != d.StageCode)).GroupBy(d => d.StageCode).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var kind = group.First().StageKind;
            var inStage = group.Where(d => InPeriod(d, kind, from, to)).ToList();
            totals.Add(new(group.Key, group.Key, group.Key, StageWords.Name(kind), int.MaxValue, inStage.Count, inStage.Sum(d => d.Amount), kind == StageKind.Open ? inStage.Sum(d => d.Weighted) : 0m));
        }

        var open = mine.Where(d => d.StageKind == StageKind.Open).ToList();
        var forecast = open.GroupBy(d => d.ExpectedClose is { } day ? $"{day.Year:0000}-{day.Month:00}" : "")
            .OrderBy(g => g.Key.Length == 0 ? 1 : 0).ThenBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new ForecastMonthDto(g.Key, g.Count(), g.Sum(d => d.Amount), g.Sum(d => d.Weighted))).ToList();

        var won = mine.Where(d => d.StageKind == StageKind.Won && InPeriod(d, StageKind.Won, from, to)).ToList();
        var lost = mine.Where(d => d.StageKind == StageKind.Lost && InPeriod(d, StageKind.Lost, from, to)).ToList();
        var (wonAmount, lostAmount) = (won.Sum(d => d.Amount), lost.Sum(d => d.Amount));
        var winRate = new WinRateDto(won.Count, lost.Count, wonAmount, lostAmount,
            won.Count + lost.Count == 0 ? null : Math.Round(100m * won.Count / (won.Count + lost.Count), 1, MidpointRounding.AwayFromZero),
            wonAmount + lostAmount == 0 ? null : Math.Round(100m * wonAmount / (wonAmount + lostAmount), 1, MidpointRounding.AwayFromZero));

        return new(company, currency, owner, from, to, totals, forecast, open.Count, open.Sum(d => d.Amount), open.Sum(d => d.Weighted),
            open.Count(d => d.ExpectedClose is { } day && day < today), winRate, overdueActivities, other);
    }

    /// <summary>Open deals are counted whatever their age; a closed deal only when it closed in the period (the days included).</summary>
    private static bool InPeriod(Opportunity d, StageKind kind, DateOnly? from, DateOnly? to)
    {
        if (kind == StageKind.Open) return true;
        if (d.ClosedAt is not { } closed) return from is null && to is null;
        var day = DateOnly.FromDateTime(closed.UtcDateTime);
        return (from is null || day >= from) && (to is null || day <= to);
    }
}

public sealed record GetPipelineQuery(string Company, string? Owner, DateOnly? From, DateOnly? To) : IQuery<Result<PipelineDto>>;

public sealed class GetPipelineHandler(
    IReadRepository<Opportunity> opportunities, IReadRepository<PipelineStage> stages, IReadRepository<Activity> activities, CompanyDirectory companies, IAccessScopes access, TimeProvider clock)
    : IQueryHandler<GetPipelineQuery, Result<PipelineDto>>
{
    public async ValueTask<Result<PipelineDto>> Handle(GetPipelineQuery query, CancellationToken ct)
    {
        if (query is { From: { } f, To: { } t } && f > t) return Result<PipelineDto>.Invalid(new ValidationError("from", "The period starts after it ends."));
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, PipelineDto>();
        var code = company.Value.Code;
        var owner = string.Equals(query.Owner?.Trim(), "me", StringComparison.OrdinalIgnoreCase) ? access.UserId ?? "-" : string.IsNullOrWhiteSpace(query.Owner) ? null : query.Owner.Trim();
        var today = ActivityWords.Today(clock);
        var deals = await opportunities.ListAsync(new OpportunitiesFilterSpec(code, null, null, owner, null), ct);
        var overdue = await activities.CountAsync(new ActivitiesFilterSpec(code, null, "overdue", owner, null, null, null, today), ct);
        return PipelineReport.Build(code, company.Value.BaseCurrency, owner, query.From, query.To, deals, await stages.ListAsync(new StagesOfCompanySpec(code), ct), overdue, today);
    }
}

public sealed record ExportDto(string FileName, byte[] Content);

public sealed record ExportPipelineQuery(string Company, string? Owner, DateOnly? From, DateOnly? To, bool Arabic) : IQuery<Result<ExportDto>>;

/// <summary>The pipeline as a workbook: stage totals, the forecast by month and the open deals behind it.</summary>
public sealed class ExportPipelineHandler(IMediator mediator, IReadRepository<Opportunity> opportunities) : IQueryHandler<ExportPipelineQuery, Result<ExportDto>>
{
    public async ValueTask<Result<ExportDto>> Handle(ExportPipelineQuery query, CancellationToken ct)
    {
        var report = await mediator.Send(new GetPipelineQuery(query.Company, query.Owner, query.From, query.To), ct);
        if (!report.IsSuccess) return report.As<PipelineDto, ExportDto>();
        var p = report.Value;
        var open = await opportunities.ListAsync(new OpportunitiesFilterSpec(p.CompanyCode, null, StageKind.Open, p.Owner, null), ct);
        return PipelineExport.Build(p, [.. open.Where(d => string.Equals(d.Currency, p.Currency, StringComparison.OrdinalIgnoreCase))], query.Arabic);
    }
}

public static class PipelineExport
{
    public static ExportDto Build(PipelineDto p, IReadOnlyList<Opportunity> openDeals, bool arabic)
    {
        string T(string en, string ar) => arabic ? ar : en;
        var title = $"{T("Pipeline", "مسار المبيعات")} - {p.CompanyCode} - {p.Currency}" + (p.Owner is null ? "" : $" - {p.Owner}")
            + (p.From is null && p.To is null ? "" : $" - {T("closed", "المغلق")} {p.From:yyyy-MM-dd} .. {p.To:yyyy-MM-dd}");
        object?[] Head(params string[] cells) => [.. cells];

        var stages = new List<SheetRow> { new([title], true), new([]), new(Head(T("Stage", "المرحلة"), T("Code", "الكود"), T("Kind", "النوع"), T("Deals", "الصفقات"), T("Amount", "المبلغ"), T("Weighted", "المرجّح")), true) };
        stages.AddRange(p.Stages.Select(s => new SheetRow([arabic ? s.NameAr : s.NameEn, s.Code, KindText(s.Kind, arabic), s.Deals, s.Amount, s.Weighted])));
        stages.Add(new([]));
        stages.Add(new([T("Open", "المفتوحة"), null, null, p.OpenDeals, p.OpenAmount, p.OpenWeighted], true));
        stages.Add(new([T("Won / lost", "رابحة / خاسرة"), null, null, $"{p.WinRate.Won} / {p.WinRate.Lost}", p.WinRate.WonAmount, p.WinRate.LostAmount]));
        stages.Add(new([T("Win rate by count (%)", "نسبة الفوز بالعدد (%)"), null, null, null, null, p.WinRate.RateByCount]));
        stages.Add(new([T("Win rate by amount (%)", "نسبة الفوز بالمبلغ (%)"), null, null, null, null, p.WinRate.RateByAmount]));

        var forecast = new List<SheetRow> { new([title], true), new([]), new(Head(T("Month", "الشهر"), T("Deals", "الصفقات"), T("Amount", "المبلغ"), T("Weighted", "المرجّح")), true) };
        forecast.AddRange(p.Forecast.Select(m => new SheetRow([m.Month.Length == 0 ? T("No expected date", "بلا تاريخ متوقع") : m.Month, m.Deals, m.Amount, m.Weighted])));
        forecast.Add(new([T("Total", "الإجمالي"), p.OpenDeals, p.OpenAmount, p.OpenWeighted], true));

        var deals = new List<SheetRow> { new([title], true), new([]),
            new(Head(T("Number", "الرقم"), T("Title", "العنوان"), T("Stage", "المرحلة"), T("Amount", "المبلغ"), T("Probability (%)", "الاحتمال (%)"), T("Weighted", "المرجّح"), T("Expected close", "الإغلاق المتوقع"), T("Owner", "المسؤول")), true) };
        deals.AddRange(openDeals.OrderBy(d => d.ExpectedClose is null).ThenBy(d => d.ExpectedClose).ThenBy(d => d.Id).Select(d =>
            new SheetRow([OpportunityWords.Number(d.Id), d.Title, d.StageCode, d.Amount, d.Probability, d.Weighted, d.ExpectedClose?.ToString("yyyy-MM-dd"), d.Owner])));

        var bytes = WorkbookWriter.Write([new(T("Stages", "المراحل"), stages), new(T("Forecast", "التوقعات"), forecast), new(T("Open deals", "الصفقات المفتوحة"), deals)], arabic);
        return new ExportDto($"pipeline-{p.CompanyCode}.xlsx", bytes);
    }

    private static string KindText(string kind, bool arabic) => kind switch
    {
        "won" => arabic ? "رابحة" : "Won",
        "lost" => arabic ? "خاسرة" : "Lost",
        _ => arabic ? "مفتوحة" : "Open"
    };
}
