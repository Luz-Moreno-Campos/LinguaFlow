using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LinguaFlow.Models
{
    public class Enrollment
    {
        public int Id { get; set; }

        
        public int StudentId { get; set; }
        public Student Student { get; set; }

        public int CourseId { get; set; }
        public Course Course { get; set; }

      
        public int TutorId { get; set; }
        public Tutor Tutor { get; set; }
    
        public DateTime EnrollmentDate { get; set; } = DateTime.UtcNow;

        /// <summary>The date of the first class: the first lesson in the week after the enrollment (null for older enrollments).</summary>
        public DateOnly? FirstClassDate { get; set; }

        public string Status { get; set; } = "Active";

        public Payment Payment { get; set; }
        public TutorFee TutorFee { get; set; }

        /// <summary>The weekly lessons the student picked from the tutor's schedule.</summary>
        public ICollection<EnrollmentLesson> Lessons { get; set; } = new List<EnrollmentLesson>();

        public ICollection<EnrollmentStatusChange> StatusChanges { get; set; } = new List<EnrollmentStatusChange>();

    }
}
