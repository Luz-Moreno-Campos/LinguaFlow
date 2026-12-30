namespace LinguaFlow.Models.ViewModels
{
    public class AdminPaymentsViewModel
    {
        public List<PaymentRowViewModel> Payments { get; set; } = new();
        public List<TutorFeeRowViewModel> Fees { get; set; } = new();

        /// <summary>The months the admin can create invoices for.</summary>
        public List<InvoiceMonthOption> InvoiceMonths { get; set; } = new();

        /// <summary>The latest students the admin chose not to invoice, with the reason.</summary>
        public List<ExclusionRowViewModel> Exclusions { get; set; } = new();

        public bool AutomaticEnabled { get; set; }

        /// <summary>The day of the month the next month's invoices are created automatically.</summary>
        public int AutomaticDay { get; set; }

        /// <summary>What the last automatic run did, for example "February 2027 invoiced on 2027-01-20: 3 created"; empty before the first run.</summary>
        public string AutomaticLastRun { get; set; } = string.Empty;
    }

    public class ExclusionRowViewModel
    {
        public string Month { get; set; } = string.Empty;
        public string StudentName { get; set; } = string.Empty;
        public string CourseTitle { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public DateTime RecordedAt { get; set; }
    }

    /// <summary>The review list: one row for every confirmed enrollment, to tick, set the period of and invoice.</summary>
    public class InvoiceReviewViewModel
    {
        /// <summary>The month chosen on the Payments page, "2027-01".</summary>
        public string Month { get; set; } = string.Empty;
        public string MonthLabel { get; set; } = string.Empty;

        /// <summary>The months a period can start or end in.</summary>
        public List<InvoiceMonthOption> Months { get; set; } = new();
        public List<InvoiceReviewRowViewModel> Rows { get; set; } = new();
        public List<string> Errors { get; set; } = new();
    }

    public class InvoiceReviewRowViewModel
    {
        public int EnrollmentId { get; set; }
        public string Student { get; set; } = string.Empty;
        public string Course { get; set; } = string.Empty;
        public bool Include { get; set; }
        public string FromMonth { get; set; } = string.Empty;
        public string ToMonth { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
        public bool ReasonMissing { get; set; }

        /// <summary>Why this enrollment cannot be invoiced; empty when it can.</summary>
        public string Problem { get; set; } = string.Empty;
        public string PeriodText { get; set; } = string.Empty;
        public int Classes { get; set; }
        public decimal Hours { get; set; }
        public decimal Total { get; set; }
    }

    /// <summary>What the review form posts back.</summary>
    public class InvoiceReviewForm
    {
        public string Month { get; set; } = string.Empty;
        public List<InvoiceRowForm> Rows { get; set; } = new();
    }

    public class InvoiceRowForm
    {
        public int EnrollmentId { get; set; }
        public bool Include { get; set; }
        public string FromMonth { get; set; } = string.Empty;
        public string ToMonth { get; set; } = string.Empty;
        public string? Reason { get; set; }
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
