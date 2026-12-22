using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.CRM.Infrastructure.Data.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Activities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "activities",
                schema: "erp_crm",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    Subject = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    LeadId = table.Column<int>(type: "int", nullable: true),
                    OpportunityId = table.Column<int>(type: "int", nullable: true),
                    Owner = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    IsDone = table.Column<bool>(type: "bit", nullable: false),
                    DoneAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_activities", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_activities_TenantId",
                schema: "erp_crm",
                table: "activities",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_activities_TenantId_CompanyCode_IsDone_DueDate",
                schema: "erp_crm",
                table: "activities",
                columns: new[] { "TenantId", "CompanyCode", "IsDone", "DueDate" });

            migrationBuilder.CreateIndex(
                name: "IX_activities_TenantId_CompanyCode_LeadId",
                schema: "erp_crm",
                table: "activities",
                columns: new[] { "TenantId", "CompanyCode", "LeadId" });

            migrationBuilder.CreateIndex(
                name: "IX_activities_TenantId_CompanyCode_OpportunityId",
                schema: "erp_crm",
                table: "activities",
                columns: new[] { "TenantId", "CompanyCode", "OpportunityId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "activities",
                schema: "erp_crm");
        }
    }
}
