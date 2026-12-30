namespace LinguaFlow.Models
{
    /// <summary>
    /// A choice of the admin: this enrollment is not invoiced for this month, and why. It is kept so the reason can be
    /// read later and so the automatic monthly run leaves the student out.
    /// </summary>
    public class InvoiceExclusion
    {
        public int Id { get; set; }

        public int EnrollmentId { get; set; }
        public Enrollment Enrollment { get; set; } = null!;

        /// <summary>The first day of the month that is not invoiced.</summary>
        public DateOnly Month { get; set; }

        /// <summary>Why the student is not invoiced (at most 200 characters).</summary>
        public string Reason { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; }
    }
}
