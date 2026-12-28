using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linguaflow.DAL.Migrations
{
    /// <inheritdoc />
    public partial class MonthlyInvoices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TutorFees_EnrollmentId",
                table: "TutorFees");

            migrationBuilder.DropIndex(
                name: "IX_Payments_EnrollmentId",
                table: "Payments");

            migrationBuilder.AddColumn<int>(
                name: "PaymentId",
                table: "TutorFees",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // Until now an enrollment had one payment and one fee, so each existing fee belongs to the payment of its enrollment.
            migrationBuilder.Sql(@"
UPDATE tf
SET tf.PaymentId = p.Id
FROM TutorFees tf
INNER JOIN Payments p ON p.EnrollmentId = tf.EnrollmentId;");

            migrationBuilder.CreateIndex(
                name: "IX_TutorFees_EnrollmentId",
                table: "TutorFees",
                column: "EnrollmentId");

            migrationBuilder.CreateIndex(
                name: "IX_TutorFees_PaymentId",
                table: "TutorFees",
                column: "PaymentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Payments_EnrollmentId_PeriodEnd",
                table: "Payments",
                columns: new[] { "EnrollmentId", "PeriodEnd" },
                unique: true,
                filter: "[PeriodEnd] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_TutorFees_Payments_PaymentId",
                table: "TutorFees",
                column: "PaymentId",
                principalTable: "Payments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TutorFees_Payments_PaymentId",
                table: "TutorFees");

            migrationBuilder.DropIndex(
                name: "IX_TutorFees_EnrollmentId",
                table: "TutorFees");

            migrationBuilder.DropIndex(
                name: "IX_TutorFees_PaymentId",
                table: "TutorFees");

            migrationBuilder.DropIndex(
                name: "IX_Payments_EnrollmentId_PeriodEnd",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "PaymentId",
                table: "TutorFees");

            migrationBuilder.CreateIndex(
                name: "IX_TutorFees_EnrollmentId",
                table: "TutorFees",
                column: "EnrollmentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Payments_EnrollmentId",
                table: "Payments",
                column: "EnrollmentId",
                unique: true);
        }
    }
}
