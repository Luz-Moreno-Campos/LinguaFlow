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

        /// <summary>The lengths a lesson can have, in minutes: 1, 1.5 or 2 hours.</summary>
        public static readonly int[] LessonDurations = { 60, 90, 120 };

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

        /// <summary>
        /// The schedule as short lines, Monday first. Days that have exactly the same times are joined, so
        /// "Monday to Saturday" and "10:00 am to 3:00 pm" make one line instead of six.
        /// </summary>
        public static List<(string Days, string Times)> Summarize(IEnumerable<TutorAvailability> blocks)
        {
            var timesByDay = blocks
                .GroupBy(b => b.Day)
                .ToDictionary(
                    g => g.Key,
                    g => string.Join(", ", g
                        .OrderBy(b => b.StartMinute)
                        .Select(b => $"{FormatTime(b.StartMinute)} to {FormatTime(b.EndMinute)}")));

            return timesByDay
                .GroupBy(entry => entry.Value)
                .Select(group => (Days: group.Select(e => e.Key).OrderBy(DayOrder).ToList(), Times: group.Key))
                .OrderBy(line => DayOrder(line.Days[0]))
                .Select(line => (DayNames(line.Days), line.Times))
                .ToList();
        }

        /// <summary>[Mon, Tue, Wed] becomes "Monday to Wednesday", [Mon, Tue] "Monday and Tuesday", [Mon, Wed, Fri] "Monday, Wednesday and Friday".</summary>
        private static string DayNames(List<DayOfWeek> days)
        {
            var runs = new List<List<DayOfWeek>>();

            foreach (var day in days)
            {
                if (runs.Count > 0 && DayOrder(day) == DayOrder(runs[^1][^1]) + 1)
                {
                    runs[^1].Add(day);
                }
                else
                {
                    runs.Add(new List<DayOfWeek> { day });
                }
            }

            var parts = runs.Select(run => run.Count switch
            {
                1 => run[0].ToString(),
                2 => $"{run[0]} and {run[1]}",
                _ => $"{run[0]} to {run[^1]}"
            }).ToList();

            return parts.Count == 1
                ? parts[0]
                : string.Join(", ", parts.Take(parts.Count - 1)) + " and " + parts[^1];
        }

        /// <summary>60 becomes "1 hour", 90 "1.5 hours", 120 "2 hours".</summary>
        public static string FormatDuration(int minutes)
        {
            var hours = minutes / 60m;
            return hours == 1m ? "1 hour" : $"{hours:0.#} hours";
        }

        /// <summary>For example "Mondays, 10:00 am to 11:30 am (1.5 hours)".</summary>
        public static string FormatLesson(DayOfWeek day, int startMinute, int durationMinutes)
            => $"{day}s, {FormatTime(startMinute)} to {FormatTime(startMinute + durationMinutes)} ({FormatDuration(durationMinutes)})";

        /// <summary>The weekly lessons as text lines, Monday first, for example "Mondays, 10:00 am to 11:30 am (1.5 hours)".</summary>
        public static List<string> DescribeLessons(IEnumerable<EnrollmentLesson> lessons)
        {
            return lessons
                .OrderBy(l => DayOrder(l.Day))
                .ThenBy(l => l.StartMinute)
                .Select(l => FormatLesson(l.Day, l.StartMinute, l.DurationMinutes))
                .ToList();
        }

        public static string FormatBlock(DayOfWeek day, int startMinute, int endMinute)
            => $"{day} {FormatTime(startMinute)} to {FormatTime(endMinute)}";
    }
}
