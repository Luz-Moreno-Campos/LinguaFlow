namespace LinguaFlow.Models
{
    /// <summary>The rules and the text for weekly schedules. Weeks start on Monday.</summary>
    public static class WeeklySchedule
    {
        /// <summary>Start and end times are on the hour or the half hour.</summary>
        public const int StepMinutes = 30;

        /// <summary>The shortest lesson is one hour, so a block shorter than that could never hold a lesson.</summary>
        public const int MinimumBlockMinutes = 60;

        public const int MinutesPerDay = 24 * 60;

        public const string TimeZoneNote = "All times are Winnipeg time.";

        /// <summary>The week as the app shows it: Monday first.</summary>
        public static readonly DayOfWeek[] DaysMondayFirst =
        {
            DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
            DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
        };

        /// <summary>Sorts days Monday first (Sunday last).</summary>
        public static int DayOrder(DayOfWeek day) => ((int)day + 6) % 7;

        /// <summary>600 becomes "10:00 am", 750 becomes "12:30 pm", 1440 becomes "12:00 am".</summary>
        public static string FormatTime(int minute)
        {
            var minuteOfDay = minute % MinutesPerDay;
            var hour24 = minuteOfDay / 60;
            var mins = minuteOfDay % 60;
            var suffix = hour24 < 12 ? "am" : "pm";
            var hour12 = hour24 % 12 == 0 ? 12 : hour24 % 12;
            return $"{hour12}:{mins:00} {suffix}";
        }

        public static string FormatBlock(DayOfWeek day, int startMinute, int endMinute)
            => $"{day} {FormatTime(startMinute)} to {FormatTime(endMinute)}";
    }
}
