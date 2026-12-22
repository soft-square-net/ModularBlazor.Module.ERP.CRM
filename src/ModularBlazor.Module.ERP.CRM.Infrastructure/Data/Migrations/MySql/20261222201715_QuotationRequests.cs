using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.CRM.Infrastructure.Data.Migrations.MySql
{
    /// <inheritdoc />
    public partial class QuotationRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "QuotationCustomer",
                table: "erp_crm_opportunities",
                type: "varchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "QuotationMessage",
                table: "erp_crm_opportunities",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "QuotationNumber",
                table: "erp_crm_opportunities",
                type: "varchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "QuotationRequestedAt",
                table: "erp_crm_opportunities",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "QuotationState",
                table: "erp_crm_opportunities",
                type: "varchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "None");

            migrationBuilder.AddColumn<string>(
                name: "CustomerNumber",
                table: "erp_crm_leads",
                type: "varchar(20)",
                maxLength: 20,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "QuotationCustomer",
                table: "erp_crm_opportunities");

            migrationBuilder.DropColumn(
                name: "QuotationMessage",
                table: "erp_crm_opportunities");

            migrationBuilder.DropColumn(
                name: "QuotationNumber",
                table: "erp_crm_opportunities");

            migrationBuilder.DropColumn(
                name: "QuotationRequestedAt",
                table: "erp_crm_opportunities");

            migrationBuilder.DropColumn(
                name: "QuotationState",
                table: "erp_crm_opportunities");

            migrationBuilder.DropColumn(
                name: "CustomerNumber",
                table: "erp_crm_leads");
        }
    }
}
