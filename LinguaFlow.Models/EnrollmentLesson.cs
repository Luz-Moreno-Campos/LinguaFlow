namespace LinguaFlow.Models
{
    /// <summary>
    /// One weekly lesson of an enrollment, for example every Monday from 10:00 am for 1.5 hours (Winnipeg time).
    /// An enrollment has one or more of them. The student picks them from the tutor's weekly schedule.
    /// </summary>
    public class EnrollmentLesson
    {
        public int Id { get; set; }

        public int EnrollmentId { get; set; }
        public Enrollment Enrollment { get; set; } = null!;

        public DayOfWeek Day { get; set; }

        /// <summary>Minutes after midnight when the lesson starts (600 = 10:00 am).</summary>
        public int StartMinute { get; set; }

        /// <summary>60, 90 or 120.</summary>
        public int DurationMinutes { get; set; }

        public int EndMinute => StartMinute + DurationMinutes;
    }
}
