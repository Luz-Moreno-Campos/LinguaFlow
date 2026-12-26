using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linguaflow.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddPaymentTaxBreakdown : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "GstAmount",
                table: "Payments",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "RstAmount",
                table: "Payments",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "Subtotal",
                table: "Payments",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            // Payments created before taxes existed had no tax: their subtotal is the whole amount.
            migrationBuilder.Sql("UPDATE [Payments] SET [Subtotal] = [Amount]");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GstAmount",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "RstAmount",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "Subtotal",
                table: "Payments");
        }
    }
}
