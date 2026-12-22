using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.CRM.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Opportunities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "erp_crm_opportunities",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    Key = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Title = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    LeadId = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    CustomerNumber = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: true),
                    Amount = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "NVARCHAR2(3)", maxLength: 3, nullable: false),
                    ExpectedClose = table.Column<string>(type: "NVARCHAR2(10)", nullable: true),
                    StageCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    StageKind = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    Probability = table.Column<decimal>(type: "DECIMAL(5,2)", precision: 5, scale: 2, nullable: false),
                    LostReasonCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: true),
                    Owner = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    Notes = table.Column<string>(type: "NVARCHAR2(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    ClosedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_crm_opportunities", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "opportunity_moves",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    FromStage = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: true),
                    ToStage = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    At = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    By = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: true),
                    Note = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
                    OpportunityId = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_opportunity_moves", x => x.Id);
                    table.ForeignKey(
                        name: "FK_opportunity_moves_erp_crm_opportunities_OpportunityId",
                        column: x => x.OpportunityId,
                        principalTable: "erp_crm_opportunities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_erp_crm_opportunities_Key",
                table: "erp_crm_opportunities",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_crm_opportunities_TenantId",
                table: "erp_crm_opportunities",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_crm_opportunities_TenantId_CompanyCode_LeadId",
                table: "erp_crm_opportunities",
                columns: new[] { "TenantId", "CompanyCode", "LeadId" });

            migrationBuilder.CreateIndex(
                name: "IX_erp_crm_opportunities_TenantId_CompanyCode_StageCode",
                table: "erp_crm_opportunities",
                columns: new[] { "TenantId", "CompanyCode", "StageCode" });

            migrationBuilder.CreateIndex(
                name: "IX_opportunity_moves_OpportunityId",
                table: "opportunity_moves",
                column: "OpportunityId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "opportunity_moves");

            migrationBuilder.DropTable(
                name: "erp_crm_opportunities");
        }
    }
}
