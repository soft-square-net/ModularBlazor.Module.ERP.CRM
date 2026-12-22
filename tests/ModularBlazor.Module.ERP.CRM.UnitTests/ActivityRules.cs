using ModularBlazor.Module.ERP.CRM.Core;
using ModularBlazor.Module.ERP.CRM.Core.ActivityAggregate;

namespace ModularBlazor.Module.ERP.CRM.UnitTests;

public sealed class ActivityRules
{
    private static readonly DateTimeOffset At = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2027, 3, 1);

    private static ActivityDetails Details(ActivityKind kind = ActivityKind.Call, string? subject = "Call back", DateOnly? due = null, int? lead = 7, int? opportunity = null, string? owner = "ann") =>
        new(kind, subject, "about the offer", kind == ActivityKind.Note ? null : due ?? Today.AddDays(2), lead, opportunity, owner);

    [Fact]
    public void ACallStartsOpenWithItsDetailsTrimmedAndTheCompanyInUpperCase()
    {
        var a = Activity.Create("hq", Details(subject: "  Call back "), false, At);

        (a.CompanyCode, a.Subject, a.Kind, a.IsDone, a.DoneAt, a.DueDate, a.Owner, a.Version).ShouldBe(("HQ", "Call back", ActivityKind.Call, false, null, Today.AddDays(2), "ann", 0));
    }

    [Fact]
    public void ANoteIsAlwaysDoneAndHasNoDueDay()
    {
        var a = Activity.Create("HQ", Details(ActivityKind.Note, "Met at the fair"), false, At);

        (a.IsDone, a.DoneAt, a.DueDate).ShouldBe((true, At, null));
        Should.Throw<DomainException>(() => Activity.Create("HQ", Details(ActivityKind.Note) with { DueDate = Today }, false, At));
        Should.Throw<DomainException>(() => a.SetDone(false, At));
        Should.Throw<DomainException>(() => a.SetDone(true, At));
    }

    [Fact]
    public void ACallMeetingOrTaskNeedsADueDay()
    {
        foreach (var kind in new[] { ActivityKind.Call, ActivityKind.Meeting, ActivityKind.Task })
            Should.Throw<DomainException>(() => Activity.Create("HQ", Details(kind) with { DueDate = null }, false, At));
    }

    [Fact]
    public void ItIsAboutExactlyOneOfALeadAndAnOpportunity()
    {
        Should.Throw<DomainException>(() => Activity.Create("HQ", Details(lead: null, opportunity: null), false, At));
        Should.Throw<DomainException>(() => Activity.Create("HQ", Details(lead: 7, opportunity: 3), false, At));
        var a = Activity.Create("HQ", Details(lead: null, opportunity: 3), false, At);
        (a.LeadId, a.OpportunityId).ShouldBe((null, 3));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("  ")]
    public void ASubjectIsNeeded(string? subject) => Should.Throw<DomainException>(() => Activity.Create("HQ", Details(subject: subject), false, At));

    [Fact]
    public void ASubjectAndNotesHaveALimit()
    {
        Should.Throw<DomainException>(() => Activity.Create("HQ", Details(subject: new string('x', 201)), false, At));
        Should.Throw<DomainException>(() => Activity.Create("HQ", Details() with { Notes = new string('x', 2001) }, false, At));
    }

    [Fact]
    public void ALoggedCallCanBeCreatedAlreadyDone()
    {
        var a = Activity.Create("HQ", Details(due: Today.AddDays(-1)), true, At);

        (a.IsDone, a.DoneAt, a.IsOverdue(Today)).ShouldBe((true, At, false));
    }

    [Fact]
    public void ItIsOverdueOnlyWhenOpenAndPastItsDay()
    {
        var a = Activity.Create("HQ", Details(due: Today), false, At);

        a.IsOverdue(Today).ShouldBeFalse();            // due today is not late yet
        a.IsOverdue(Today.AddDays(1)).ShouldBeTrue();
        a.SetDone(true, At.AddDays(2));
        a.IsOverdue(Today.AddDays(5)).ShouldBeFalse(); // done
        Activity.Create("HQ", Details(ActivityKind.Note), false, At).IsOverdue(Today.AddDays(9)).ShouldBeFalse();
    }

    [Fact]
    public void DoneAndReopenKeepTheTimeAndBumpTheVersion()
    {
        var a = Activity.Create("HQ", Details(), false, At);

        a.SetDone(true, At.AddDays(1));
        (a.IsDone, a.DoneAt, a.Version).ShouldBe((true, At.AddDays(1), 1));
        a.SetDone(false, At.AddDays(2));
        (a.IsDone, a.DoneAt, a.Version).ShouldBe((false, null, 2));
        Should.Throw<DomainException>(() => a.SetDone(false, At)); // already open
    }

    [Fact]
    public void ChangingTheDetailsKeepsTheKindAndWhatItIsAbout()
    {
        var a = Activity.Create("HQ", Details(), false, At);

        a.Update(Details(subject: "Call back tomorrow", due: Today.AddDays(1)));
        (a.Subject, a.DueDate, a.Version).ShouldBe(("Call back tomorrow", Today.AddDays(1), 1));

        Should.Throw<DomainException>(() => a.Update(Details(ActivityKind.Meeting)));
        Should.Throw<DomainException>(() => a.Update(Details(lead: 8)));
        Should.Throw<DomainException>(() => a.Update(Details(lead: null, opportunity: 3)));
    }
}
