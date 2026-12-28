namespace LinguaFlow.Models.ViewModels
{
    /// <summary>One row of the schedule form. A row with nothing filled in is ignored.</summary>
    public class ScheduleBlockInput
    {
        public DayOfWeek? Day { get; set; }

        /// <summary>Minutes after midnight (600 = 10:00 am).</summary>
        public int? StartMinute { get; set; }

        public int? EndMinute { get; set; }
    }
}
