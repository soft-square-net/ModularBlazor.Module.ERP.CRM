using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace ModularBlazor.Module.ERP.CRM.Infrastructure.Data.Migrations.MySql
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
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    TenantId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    Kind = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false),
                    Subject = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    Notes = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    LeadId = table.Column<int>(type: "int", nullable: true),
                    OpportunityId = table.Column<int>(type: "int", nullable: true),
                    Owner = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    IsDone = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    DoneAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_crm_activities", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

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
