namespace LinguaFlow.Models
{
    /// <summary>Statuses shared by student payments and tutor fees.</summary>
    public static class PaymentStatus
    {
        public const string Pending = "Pending";
        public const string Paid = "Paid";
    }

    /// <summary>The ways the admin can record that a student paid.</summary>
    public static class PaymentMethods
    {
        public static readonly IReadOnlyList<string> All = new[]
        {
            "Cash",
            "E-transfer",
            "Card",
            "Other"
        };

        public static bool IsValid(string? method)
        {
            return method != null && All.Contains(method);
        }
    }
}
