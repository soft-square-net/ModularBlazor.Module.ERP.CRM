using ModularBlazor.Module.ERP.CRM.Core;
using ModularBlazor.Module.ERP.CRM.Core.LeadAggregate;

namespace ModularBlazor.Module.ERP.CRM.UnitTests;

public sealed class LeadRules
{
    private static readonly DateTimeOffset At = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);

    private static LeadDetails Details(string? name = "Mona Adel", string? source = "web", string? phone = "+20 100 123 4567", string? email = "mona@example.com", IReadOnlyList<ContactDetails>? contacts = null) =>
        new(LeadKind.Person, name, "Nile Press", source, phone, email, "ann", "Met at the fair", contacts ?? []);

    [Fact]
    public void ALeadStartsNewWithItsDetailsTrimmedAndTheCompanyInUpperCase()
    {
        var lead = Lead.Create("hq", Details(name: "  Mona Adel "), At);

        (lead.CompanyCode, lead.Name, lead.OrganizationName, lead.Source, lead.Status, lead.Owner, lead.Version, lead.CreatedAt).ShouldBe(("HQ", "Mona Adel", "Nile Press", "web", LeadStatus.New, "ann", 0, At));
    }

    [Fact]
    public void ANameIsNeededAndSoIsAKnownSource()
    {
        Should.Throw<DomainException>(() => Lead.Create("HQ", Details(name: "  "), At));
        Should.Throw<DomainException>(() => Lead.Create("HQ", Details(name: new string('x', 201)), At));
        Should.Throw<DomainException>(() => Lead.Create("HQ", Details(source: "billboard"), At));
        Lead.Create("HQ", Details(source: "  "), At).Source.ShouldBeNull();
        Lead.Create("HQ", Details(source: "REFERRAL"), At).Source.ShouldBe("referral");
    }

    [Theory]
    [InlineData("12")]
    [InlineData("call me")]
    [InlineData("+++")]
    public void ABadPhoneIsRefused(string phone) => Should.Throw<DomainException>(() => Lead.Create("HQ", Details(phone: phone), At));

    [Theory]
    [InlineData("nobody")]
    [InlineData("a@b")]
    [InlineData("a@@b.com")]
    [InlineData("a b@c.com")]
    [InlineData("@c.com")]
    [InlineData("a@c.")]
    public void ABadEmailIsRefused(string email) => Should.Throw<DomainException>(() => Lead.Create("HQ", Details(email: email), At));

    [Fact]
    public void PhoneAndEmailAreOptional()
    {
        var lead = Lead.Create("HQ", Details(phone: " ", email: null), At);

        (lead.Phone, lead.Email).ShouldBe((null, null));
    }

    [Fact]
    public void ContactsNeedANameAndOnlyOneIsMain()
    {
        var ok = Lead.Create("HQ", Details(contacts: [new("Omar", "CEO", "01001234567", "omar@example.com", true), new("Sara", null, null, null, false)]), At);

        ok.Contacts.Select(c => (c.Name, c.IsPrimary)).ShouldBe([("Omar", true), ("Sara", false)]);
        Should.Throw<DomainException>(() => Lead.Create("HQ", Details(contacts: [new(" ", null, null, null, false)]), At));
        Should.Throw<DomainException>(() => Lead.Create("HQ", Details(contacts: [new("A", null, null, null, true), new("B", null, null, null, true)]), At));
        Should.Throw<DomainException>(() => Lead.Create("HQ", Details(contacts: [new("A", null, null, "bad", false)]), At));
        Should.Throw<DomainException>(() => Lead.Create("HQ", Details(contacts: [.. Enumerable.Range(0, 21).Select(i => new ContactDetails("C" + i, null, null, null, false))]), At));
    }

    [Fact]
    public void ChangingAsLeadReplacesItsContactsAndBumpsTheVersion()
    {
        var lead = Lead.Create("HQ", Details(contacts: [new("Omar", null, null, null, false)]), At);

        lead.Update(Details(name: "Mona A.", contacts: [new("Sara", null, null, null, false)]));

        (lead.Name, lead.Version).ShouldBe(("Mona A.", 1));
        lead.Contacts.Select(c => c.Name).ShouldBe(["Sara"]);
    }

    [Fact]
    public void StatusMovesForwardAndBackOnlyWhereAllowed()
    {
        var lead = Lead.Create("HQ", Details(), At);
        var later = At.AddDays(1);

        lead.ChangeStatus(LeadStatus.Contacted, null, later);
        lead.ChangeStatus(LeadStatus.Qualified, null, later);
        lead.ChangeStatus(LeadStatus.Contacted, null, later);   // a qualified lead can go back
        lead.ChangeStatus(LeadStatus.Qualified, null, later);

        (lead.Status, lead.StatusChangedAt, lead.Version).ShouldBe((LeadStatus.Qualified, later, 4));
        Should.Throw<DomainException>(() => lead.ChangeStatus(LeadStatus.New, null, later));        // never back to new directly
        Should.Throw<DomainException>(() => lead.ChangeStatus(LeadStatus.Qualified, null, later));  // not to where it is
    }

    [Fact]
    public void DisqualifyingNeedsAReasonWhichReopeningClears()
    {
        var lead = Lead.Create("HQ", Details(), At);

        Should.Throw<DomainException>(() => lead.ChangeStatus(LeadStatus.Disqualified, "  ", At));
        lead.ChangeStatus(LeadStatus.Disqualified, "No budget this year", At);
        (lead.Status, lead.DisqualifiedReason).ShouldBe((LeadStatus.Disqualified, "No budget this year"));
        Should.Throw<DomainException>(() => lead.ChangeStatus(LeadStatus.Qualified, null, At));    // only reopening is allowed
        lead.ChangeStatus(LeadStatus.New, null, At);
        (lead.Status, lead.DisqualifiedReason).ShouldBe((LeadStatus.New, null));
    }
}
