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
        public bool PaymentReceived { get; set; }
        public decimal Amount { get; set; }
        public bool CanPayByCard { get; set; }

        public DateOnly? FirstClassDate { get; set; }

        /// <summary>The weekly lessons, one text line each.</summary>
        public List<string> Lessons { get; set; } = new();
    }

}
