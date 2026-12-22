using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace ModularBlazor.Module.ERP.CRM.Infrastructure.Data.Migrations.MySql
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
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    TenantId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    Key = table.Column<Guid>(type: "char(36)", nullable: false),
                    CompanyCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    Title = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    LeadId = table.Column<int>(type: "int", nullable: true),
                    CustomerNumber = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true),
                    Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "varchar(3)", maxLength: 3, nullable: false),
                    ExpectedClose = table.Column<DateOnly>(type: "date", nullable: true),
                    StageCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    StageKind = table.Column<string>(type: "varchar(10)", maxLength: 10, nullable: false),
                    Probability = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    LostReasonCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true),
                    Owner = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    Notes = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ClosedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_crm_opportunities", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "opportunity_moves",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    FromStage = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true),
                    ToStage = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    At = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    By = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: true),
                    Note = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    OpportunityId = table.Column<int>(type: "int", nullable: false)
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
                })
                .Annotation("MySQL:Charset", "utf8mb4");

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
