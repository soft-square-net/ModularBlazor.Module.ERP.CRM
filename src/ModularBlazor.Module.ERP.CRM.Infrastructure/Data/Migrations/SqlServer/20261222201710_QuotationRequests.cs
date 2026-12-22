using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.CRM.Infrastructure.Data.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class QuotationRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "QuotationCustomer",
                schema: "erp_crm",
                table: "opportunities",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "QuotationMessage",
                schema: "erp_crm",
                table: "opportunities",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "QuotationNumber",
                schema: "erp_crm",
                table: "opportunities",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "QuotationRequestedAt",
                schema: "erp_crm",
                table: "opportunities",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "QuotationState",
                schema: "erp_crm",
                table: "opportunities",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "None");

            migrationBuilder.AddColumn<string>(
                name: "CustomerNumber",
                schema: "erp_crm",
                table: "leads",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "QuotationCustomer",
                schema: "erp_crm",
                table: "opportunities");

            migrationBuilder.DropColumn(
                name: "QuotationMessage",
                schema: "erp_crm",
                table: "opportunities");

            migrationBuilder.DropColumn(
                name: "QuotationNumber",
                schema: "erp_crm",
                table: "opportunities");

            migrationBuilder.DropColumn(
                name: "QuotationRequestedAt",
                schema: "erp_crm",
                table: "opportunities");

            migrationBuilder.DropColumn(
                name: "QuotationState",
                schema: "erp_crm",
                table: "opportunities");

            migrationBuilder.DropColumn(
                name: "CustomerNumber",
                schema: "erp_crm",
                table: "leads");
        }
    }
}
