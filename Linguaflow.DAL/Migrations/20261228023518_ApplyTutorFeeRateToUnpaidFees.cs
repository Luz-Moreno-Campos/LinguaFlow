using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Linguaflow.DAL.Migrations
{
    /// <inheritdoc />
    public partial class ApplyTutorFeeRateToUnpaidFees : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The tutor fee is 60% of the amount before tax. Enrollments booked before that rule get it too,
            // but only while the fee is still unpaid: a fee that was already paid is a record of money paid and stays as it was.
            migrationBuilder.Sql(@"
UPDATE tf
SET tf.FeeAmount = ROUND(p.Subtotal * 0.60, 2)
FROM TutorFees tf
INNER JOIN Payments p ON p.EnrollmentId = tf.EnrollmentId
WHERE tf.Status <> 'Paid'
  AND tf.FeeAmount <> ROUND(p.Subtotal * 0.60, 2);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The earlier amounts are not kept, so there is nothing to restore.
        }
    }
}
