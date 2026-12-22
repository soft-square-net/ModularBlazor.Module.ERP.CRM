using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.CRM.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Leads : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "erp_crm_leads",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Kind = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    Name = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    OrganizationName = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    Source = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: true),
                    Phone = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: true),
                    Email = table.Column<string>(type: "NVARCHAR2(254)", maxLength: 254, nullable: true),
                    Owner = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    Notes = table.Column<string>(type: "NVARCHAR2(2000)", maxLength: 2000, nullable: true),
                    Status = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    DisqualifiedReason = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    StatusChangedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_crm_leads", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "lead_contacts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    Name = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    Title = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    Phone = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: true),
                    Email = table.Column<string>(type: "NVARCHAR2(254)", maxLength: 254, nullable: true),
                    IsPrimary = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    LeadId = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lead_contacts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_lead_contacts_erp_crm_leads_LeadId",
                        column: x => x.LeadId,
                        principalTable: "erp_crm_leads",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_erp_crm_leads_TenantId",
                table: "erp_crm_leads",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_crm_leads_TenantId_CompanyCode_Owner",
                table: "erp_crm_leads",
                columns: new[] { "TenantId", "CompanyCode", "Owner" });

            migrationBuilder.CreateIndex(
                name: "IX_erp_crm_leads_TenantId_CompanyCode_Status_CreatedAt",
                table: "erp_crm_leads",
                columns: new[] { "TenantId", "CompanyCode", "Status", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_lead_contacts_LeadId",
                table: "lead_contacts",
                column: "LeadId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "lead_contacts");

            migrationBuilder.DropTable(
                name: "erp_crm_leads");
        }
    }
}
