using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linguaflow.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AutomaticInvoices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AutomaticInvoiceRuns",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Month = table.Column<DateOnly>(type: "date", nullable: false),
                    RanAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Created = table.Column<int>(type: "int", nullable: false),
                    AlreadyInvoiced = table.Column<int>(type: "int", nullable: false),
                    NoClasses = table.Column<int>(type: "int", nullable: false),
                    NoLessons = table.Column<int>(type: "int", nullable: false),
                    LeftOut = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AutomaticInvoiceRuns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "InvoiceAutomationSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    Enabled = table.Column<bool>(type: "bit", nullable: false),
                    DayOfMonth = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_InvoiceAutomationSettings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AutomaticInvoiceRuns_Month",
                table: "AutomaticInvoiceRuns",
                column: "Month",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AutomaticInvoiceRuns");

            migrationBuilder.DropTable(
                name: "InvoiceAutomationSettings");
        }
    }
}
