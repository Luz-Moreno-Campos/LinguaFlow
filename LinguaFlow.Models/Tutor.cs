using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;


namespace LinguaFlow.Models
{
    public class Tutor
    {
        public int Id { get; set; }

        public string FirstName { get; set; } 

        public string LastName { get; set; } 

        // The email links the tutor profile to the login account (same idea as a student).
        // It is optional only for tutors created before accounts existed; an admin adds it.
        public string? Email { get; set; }
        public string? Bio { get; set; } = string.Empty;

        // Tutor teaches only one language
        public int LanguageId { get; set; }
        public Language Language { get; set; }

        public string Availability { get; set; }

        // The weekly schedule students pick lessons from
        public ICollection<TutorAvailability> AvailabilitySlots { get; set; } = new List<TutorAvailability>();

    
        // Many-to-many : tutor delivers many courses, and courses can be delivered by many teachers
        public ICollection<Course> Courses { get; set; } = new List<Course>();


        //One-to-many: a tutor can have many fees, each fee belongs to one tutor
        public ICollection<TutorFee> TutorFees { get; set; } = new List<TutorFee>();


        //One-to-many: a tutor can have many enrollments, each enrollment belongs to one tutor
        public List<Enrollment> Enrollments { get; set; } = new List<Enrollment>();

    }

}
