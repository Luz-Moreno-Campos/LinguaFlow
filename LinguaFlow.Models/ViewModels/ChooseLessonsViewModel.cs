namespace LinguaFlow.Models.ViewModels
{
    /// <summary>One row of the lesson form. A row with nothing filled in is ignored.</summary>
    public class LessonInputRow
    {
        public DayOfWeek? Day { get; set; }

        /// <summary>Minutes after midnight (600 = 10:00 am).</summary>
        public int? StartMinute { get; set; }

        /// <summary>60, 90 or 120.</summary>
        public int? DurationMinutes { get; set; }
    }

    /// <summary>The page where a student picks their weekly lessons from the tutor's free times.</summary>
    public class ChooseLessonsViewModel
    {
        public int TutorId { get; set; }
        public string TutorName { get; set; } = string.Empty;
        public int CourseId { get; set; }
        public string CourseTitle { get; set; } = string.Empty;
        public decimal HourlyRate { get; set; }

        /// <summary>The tutor's schedule minus what other students already booked.</summary>
        public List<FreeInterval> FreeTimes { get; set; } = new();

        public List<LessonInputRow> Lessons { get; set; } = new();

        public List<string> Errors { get; set; } = new();
    }
}
