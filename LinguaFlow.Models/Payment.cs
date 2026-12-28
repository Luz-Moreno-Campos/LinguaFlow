using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LinguaFlow.Models
{
    public class Payment
    {
        public int Id { get; set; }
       
        public int EnrollmentId { get; set; }
        public Enrollment Enrollment { get; set; }
      
        /// <summary>The first day of the classes this payment covers (null for payments made before billing by the hour).</summary>
        public DateOnly? PeriodStart { get; set; }

        /// <summary>The last day of the calendar month this payment covers.</summary>
        public DateOnly? PeriodEnd { get; set; }

        /// <summary>The hours of class this payment covers.</summary>
        public decimal Hours { get; set; }

        /// <summary>The price of one hour when the payment was created.</summary>
        public decimal HourlyRate { get; set; }

        /// <summary>The total the student pays: the course price plus both taxes.</summary>
        public decimal Amount { get; set; }

        /// <summary>The course price before tax.</summary>
        public decimal Subtotal { get; set; }

        public decimal GstAmount { get; set; }

        public decimal RstAmount { get; set; }
 
        public string Status { get; set; } = "Pending";

        public string Method { get; set; } = string.Empty;
 
        public DateTime CreatedAt { get; set; } 

        public DateTime? PaidAt { get; set; }

        /// <summary>The tutor's fee for this payment.</summary>
        public TutorFee? TutorFee { get; set; }
    }
}

