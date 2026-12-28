using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LinguaFlow.Models.ViewModels
{
    public class EnrollmentDetailsViewModel
    {
        public int Id { get; set; }

        public string StudentName { get; set; }
        public string TutorName { get; set; }
        public string CourseTitle { get; set; }

        public DateTime EnrollmentDate { get; set; }
        public string Status { get; set; }

        public DateOnly? FirstClassDate { get; set; }
        public List<string> Lessons { get; set; } = new();

        /// <summary>The first payment and each monthly invoice, with the tutor's fee for each.</summary>
        public List<EnrollmentPaymentRowViewModel> Payments { get; set; } = new();

        public List<StatusChangeViewModel> History { get; set; } = new();
    }

    public class EnrollmentPaymentRowViewModel
    {
        public string Label { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string Status { get; set; } = string.Empty;
        public decimal TutorFee { get; set; }
    }

    public class StatusChangeViewModel
    {
        public DateTime ChangedAt { get; set; }
        public string ChangedBy { get; set; } = string.Empty;
        public string FromStatus { get; set; } = string.Empty;
        public string ToStatus { get; set; } = string.Empty;
        public string Reason { get; set; } = string.Empty;
    }
}

