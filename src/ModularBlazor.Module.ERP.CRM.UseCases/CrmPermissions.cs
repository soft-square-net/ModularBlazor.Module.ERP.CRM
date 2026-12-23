namespace ModularBlazor.Module.ERP.CRM.UseCases;

public static class CrmPermissions
{
    public const string SetupRead = "erp-crm.setup.read";
    public const string SetupWrite = "erp-crm.setup.write";
    public const string LeadRead = "erp-crm.lead.read";
    public const string LeadWrite = "erp-crm.lead.write";
    public const string OpportunityRead = "erp-crm.opportunity.read";
    public const string OpportunityWrite = "erp-crm.opportunity.write";
    public const string ActivityRead = "erp-crm.activity.read";
    public const string ActivityWrite = "erp-crm.activity.write";
    public const string Replay = "erp-crm.replay";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(SetupRead, "View the pipeline stages and lost reasons"),
        new(SetupWrite, "Create and change pipeline stages and lost reasons") { BlockedWhileActing = true },
        new(LeadRead, "View leads and their contacts"),
        new(LeadWrite, "Create and change leads, and move them between statuses") { BlockedWhileActing = true },
        new(OpportunityRead, "View opportunities and their stage history"),
        new(OpportunityWrite, "Create and change opportunities, and move them between stages") { BlockedWhileActing = true },
        new(ActivityRead, "View calls, meetings, tasks and notes"),
        new(ActivityWrite, "Create and change activities, and mark them done") { BlockedWhileActing = true },
        new(Replay, "Send the opportunities again to the modules that listen to them (for a module added later)") { BlockedWhileActing = true }
    ];
}
