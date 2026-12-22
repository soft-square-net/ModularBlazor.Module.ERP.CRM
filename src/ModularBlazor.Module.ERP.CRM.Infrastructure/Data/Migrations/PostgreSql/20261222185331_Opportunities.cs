using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace ModularBlazor.Module.ERP.CRM.Infrastructure.Data.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Opportunities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "opportunities",
                schema: "erp_crm",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    TenantId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Key = table.Column<Guid>(type: "uuid", nullable: false),
                    CompanyCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    LeadId = table.Column<int>(type: "integer", nullable: true),
                    CustomerNumber = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Amount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    ExpectedClose = table.Column<DateOnly>(type: "date", nullable: true),
                    StageCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    StageKind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Probability = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    LostReasonCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Owner = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ClosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    Version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_opportunities", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "opportunity_moves",
                schema: "erp_crm",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FromStage = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    ToStage = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    By = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    OpportunityId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_opportunity_moves", x => x.Id);
                    table.ForeignKey(
                        name: "FK_opportunity_moves_opportunities_OpportunityId",
                        column: x => x.OpportunityId,
                        principalSchema: "erp_crm",
                        principalTable: "opportunities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_opportunities_Key",
                schema: "erp_crm",
                table: "opportunities",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_opportunities_TenantId",
                schema: "erp_crm",
                table: "opportunities",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_opportunities_TenantId_CompanyCode_LeadId",
                schema: "erp_crm",
                table: "opportunities",
                columns: new[] { "TenantId", "CompanyCode", "LeadId" });

            migrationBuilder.CreateIndex(
                name: "IX_opportunities_TenantId_CompanyCode_StageCode",
                schema: "erp_crm",
                table: "opportunities",
                columns: new[] { "TenantId", "CompanyCode", "StageCode" });

            migrationBuilder.CreateIndex(
                name: "IX_opportunity_moves_OpportunityId",
                schema: "erp_crm",
                table: "opportunity_moves",
                column: "OpportunityId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "opportunity_moves",
                schema: "erp_crm");

            migrationBuilder.DropTable(
                name: "opportunities",
                schema: "erp_crm");
        }
    }
}
