namespace LinguaFlow.Models
{
    /// <summary>The statuses an enrollment can have.</summary>
    public static class EnrollmentStatus
    {
        public const string PendingConfirmation = "PendingConfirmation";
        public const string Confirmed = "Confirmed";
        public const string Active = "Active";
        public const string Cancelled = "Cancelled";

        public static readonly IReadOnlyList<string> All = new[]
        {
            PendingConfirmation,
            Confirmed,
            Active,
            Cancelled
        };

        public static bool IsValid(string? status)
        {
            return status != null && All.Contains(status);
        }
    }
}
