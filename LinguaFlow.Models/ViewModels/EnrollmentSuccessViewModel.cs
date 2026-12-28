using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LinguaFlow.Models.ViewModels
{
    public class EnrollmentSuccessViewModel
    {
        public Tutor Tutor { get; set; }
        public Course Course { get; set; }

        public DateOnly? FirstClassDate { get; set; }

        /// <summary>The weekly lessons, one text line each.</summary>
        public List<string> Lessons { get; set; } = new();

        /// <summary>The total of the first payment, taxes included.</summary>
        public decimal Amount { get; set; }

        public DateOnly? PeriodStart { get; set; }
    }

}
