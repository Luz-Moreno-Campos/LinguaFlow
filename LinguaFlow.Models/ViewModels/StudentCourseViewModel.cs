using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LinguaFlow.Models.ViewModels
{
    public class StudentCourseViewModel
    {
        public int EnrollmentId { get; set; }
        public string CourseTitle { get; set; }
        public string TutorName { get; set; }
        public DateTime EnrollmentDate { get; set; }
        public string Status { get; set; }

        /// <summary>The first payment and every monthly invoice, oldest first.</summary>
        public List<StudentPaymentViewModel> Payments { get; set; } = new();

        public DateOnly? FirstClassDate { get; set; }

        /// <summary>The weekly lessons, one text line each.</summary>
        public List<string> Lessons { get; set; } = new();
    }

    /// <summary>One payment of an enrollment as the student sees it, for example "March 2026".</summary>
    public class StudentPaymentViewModel
    {
        public int PaymentId { get; set; }
        public string Label { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public bool Received { get; set; }
        public bool CanPayByCard { get; set; }
    }
}
