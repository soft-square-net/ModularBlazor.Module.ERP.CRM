using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.CRM.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "erp_crm_companies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    Code = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    NameEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    BaseCurrency = table.Column<string>(type: "NVARCHAR2(3)", maxLength: 3, nullable: false),
                    IsActive = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    SourceVersion = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_crm_companies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_crm_integration_inbox",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    Type = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    Source = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    ProcessedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_crm_integration_inbox", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_crm_integration_outbox",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    Type = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    Envelope = table.Column<string>(type: "NVARCHAR2(2000)", nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    SentAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    Attempts = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LastError = table.Column<string>(type: "NVARCHAR2(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_crm_integration_outbox", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_crm_lost_reasons",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Code = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    NameEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    IsActive = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_crm_lost_reasons", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_crm_pipeline_stages",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Code = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    NameEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    Kind = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    Order = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Probability = table.Column<decimal>(type: "DECIMAL(5,2)", precision: 5, scale: 2, nullable: false),
                    IsActive = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_crm_pipeline_stages", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_erp_crm_companies_TenantId",
                table: "erp_crm_companies",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_crm_companies_TenantId_Code",
                table: "erp_crm_companies",
                columns: new[] { "TenantId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_crm_integration_inbox_ProcessedAt",
                table: "erp_crm_integration_inbox",
                column: "ProcessedAt");

            migrationBuilder.CreateIndex(
                name: "IX_erp_crm_integration_outbox_SentAt_OccurredAt",
                table: "erp_crm_integration_outbox",
                columns: new[] { "SentAt", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_erp_crm_lost_reasons_TenantId",
                table: "erp_crm_lost_reasons",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_crm_lost_reasons_TenantId_CompanyCode_Code",
                table: "erp_crm_lost_reasons",
                columns: new[] { "TenantId", "CompanyCode", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_crm_pipeline_stages_TenantId",
                table: "erp_crm_pipeline_stages",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_crm_pipeline_stages_TenantId_CompanyCode_Code",
                table: "erp_crm_pipeline_stages",
                columns: new[] { "TenantId", "CompanyCode", "Code" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "erp_crm_companies");

            migrationBuilder.DropTable(
                name: "erp_crm_integration_inbox");

            migrationBuilder.DropTable(
                name: "erp_crm_integration_outbox");

            migrationBuilder.DropTable(
                name: "erp_crm_lost_reasons");

            migrationBuilder.DropTable(
                name: "erp_crm_pipeline_stages");
        }
    }
}
