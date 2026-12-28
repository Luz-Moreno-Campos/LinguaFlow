namespace LinguaFlow.Models.ViewModels
{
    public class AdminPaymentsViewModel
    {
        public List<PaymentRowViewModel> Payments { get; set; } = new();
        public List<TutorFeeRowViewModel> Fees { get; set; } = new();

        /// <summary>The months the admin can create invoices for.</summary>
        public List<InvoiceMonthOption> InvoiceMonths { get; set; } = new();
    }

    /// <summary>A month in the "Create invoices" list: Value is "2027-01", Label is "January 2027".</summary>
    public record InvoiceMonthOption(string Value, string Label, bool Selected);

    public class PaymentRowViewModel
    {
        public int Id { get; set; }
        public string StudentName { get; set; } = string.Empty;
        public string CourseTitle { get; set; } = string.Empty;

        /// <summary>The month the payment is for, for example "March 2026".</summary>
        public string Period { get; set; } = string.Empty;
        public string EnrollmentStatus { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string Status { get; set; } = string.Empty;
        public string Method { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime? PaidAt { get; set; }
    }

    public class TutorFeeRowViewModel
    {
        public int Id { get; set; }
        public string TutorName { get; set; } = string.Empty;
        public string StudentName { get; set; } = string.Empty;
        public string CourseTitle { get; set; } = string.Empty;
        public string Period { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime? PaidAt { get; set; }
    }
}
