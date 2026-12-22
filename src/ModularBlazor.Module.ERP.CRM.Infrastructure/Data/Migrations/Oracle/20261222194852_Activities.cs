using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.CRM.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Activities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "erp_crm_activities",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Kind = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    Subject = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    Notes = table.Column<string>(type: "NVARCHAR2(2000)", maxLength: 2000, nullable: true),
                    DueDate = table.Column<string>(type: "NVARCHAR2(10)", nullable: true),
                    LeadId = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    OpportunityId = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    Owner = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    IsDone = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    DoneAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_crm_activities", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_erp_crm_activities_TenantId",
                table: "erp_crm_activities",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_crm_activities_TenantId_CompanyCode_IsDone_DueDate",
                table: "erp_crm_activities",
                columns: new[] { "TenantId", "CompanyCode", "IsDone", "DueDate" });

            migrationBuilder.CreateIndex(
                name: "IX_erp_crm_activities_TenantId_CompanyCode_LeadId",
                table: "erp_crm_activities",
                columns: new[] { "TenantId", "CompanyCode", "LeadId" });

            migrationBuilder.CreateIndex(
                name: "IX_erp_crm_activities_TenantId_CompanyCode_OpportunityId",
                table: "erp_crm_activities",
                columns: new[] { "TenantId", "CompanyCode", "OpportunityId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "erp_crm_activities");
        }
    }
}
