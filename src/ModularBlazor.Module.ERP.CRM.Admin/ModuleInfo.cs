using soft.square.net.ModularBlazor.Abstractions;
using soft.square.net.ModularBlazor.Abstractions.Shell;

// Default settings of this client module: read by the WebApi's client-modules core module when the file is uploaded.
// Open to every signed-in user: what each one may do is decided by the API (erp-crm.* permissions in the user's
// tenant), and the page shows its answer.
[assembly: ClientModule(Name = "CRM", Layout = "default", RoutePrefixes = new[] { "erp-crm" },
    Dependencies = new[] { "ModularBlazor.Module.ERP.CRM.Client" }, Styles = new[] { "erp-crm.css" })]

// Its group in the main menu. The title is English; i18n/ar.json translates it.
[assembly: MenuGroup("crm", "CRM", Icon = "users", Order = 58)]
[assembly: MenuLink("erp-crm-pipeline", "Pipeline", "erp-crm/pipeline", Parent = "crm", Order = 4)]
[assembly: MenuLink("erp-crm-setup", "Pipeline setup", "erp-crm/setup", Parent = "crm", Order = 3)]
[assembly: MenuLink("erp-crm-activities", "Activities", "erp-crm/activities", Parent = "crm", Order = 2)]
[assembly: MenuLink("erp-crm-opportunities", "Opportunities", "erp-crm/opportunities", Parent = "crm", Order = 1)]
[assembly: MenuLink("erp-crm-leads", "Leads", "erp-crm/leads", Parent = "crm", Order = 0)]
