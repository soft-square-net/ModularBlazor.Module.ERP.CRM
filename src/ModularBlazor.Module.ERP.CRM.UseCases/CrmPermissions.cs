namespace ModularBlazor.Module.ERP.CRM.UseCases;

public static class CrmPermissions
{
    public const string SetupRead = "erp-crm.setup.read";
    public const string SetupWrite = "erp-crm.setup.write";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(SetupRead, "View the pipeline stages and lost reasons"),
        new(SetupWrite, "Create and change pipeline stages and lost reasons") { BlockedWhileActing = true }
    ];
}
