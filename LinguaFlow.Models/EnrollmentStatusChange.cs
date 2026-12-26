namespace LinguaFlow.Models
{
    /// <summary>One status change an admin made by hand, kept so every override can be explained later.</summary>
    public class EnrollmentStatusChange
    {
        public int Id { get; set; }

        public int EnrollmentId { get; set; }
        public Enrollment Enrollment { get; set; } = null!;

        public string FromStatus { get; set; } = string.Empty;

        public string ToStatus { get; set; } = string.Empty;

        /// <summary>Why the admin changed it. Required.</summary>
        public string Reason { get; set; } = string.Empty;

        /// <summary>The login (email) of the admin who made the change.</summary>
        public string ChangedBy { get; set; } = string.Empty;

        public DateTime ChangedAt { get; set; }
    }
}
