namespace LinguaFlow.Models
{
    /// <summary>
    /// One block of time in a tutor's weekly schedule, for example Monday 10:00 to 14:00.
    /// Times are minutes after midnight, in Winnipeg time, in steps of 30 minutes.
    /// </summary>
    public class TutorAvailability
    {
        public int Id { get; set; }

        public int TutorId { get; set; }
        public Tutor Tutor { get; set; } = null!;

        public DayOfWeek Day { get; set; }

        /// <summary>Minutes after midnight when the block starts (600 = 10:00).</summary>
        public int StartMinute { get; set; }

        /// <summary>Minutes after midnight when the block ends (840 = 14:00; 1440 = midnight at the end of the day).</summary>
        public int EndMinute { get; set; }
    }
}
