namespace LinguaFlow.Models.ViewModels
{
    public class AdminPaymentsViewModel
    {
        public List<PaymentRowViewModel> Payments { get; set; } = new();
        public List<TutorFeeRowViewModel> Fees { get; set; } = new();
    }

    public class PaymentRowViewModel
    {
        public int Id { get; set; }
        public string StudentName { get; set; } = string.Empty;
        public string CourseTitle { get; set; } = string.Empty;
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
        public decimal Amount { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public DateTime? PaidAt { get; set; }
    }
}
