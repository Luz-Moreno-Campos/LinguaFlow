using System.Globalization;
using LinguaFlow.Models;

namespace LinguaFlow.BLL
{
    /// <summary>One class on one date, for example Monday December 28 from 10:00 am for 90 minutes.</summary>
    public record ClassSession(DateOnly Date, int StartMinute, int DurationMinutes)
    {
        public int EndMinute => StartMinute + DurationMinutes;
    }

    /// <summary>
    /// What a student is charged for one calendar month: the classes of their weekly lessons that fall in that month.
    /// </summary>
    public record BillingPeriod(DateOnly FirstClassDate, DateOnly PeriodEnd, IReadOnlyList<ClassSession> Sessions)
    {
        public decimal Hours => Sessions.Sum(s => s.DurationMinutes) / 60m;
    }

    /// <summary>
    /// The billing rules. Weeks start on Monday. Classes always start the week after the enrollment, so the student has
    /// time to pay. Each charge covers one calendar month: the number of classes of that month times their hours.
    /// </summary>
    public static class BillingCalendar
    {
        /// <summary>"January 2027", "January to March 2027" or "November 2026 to January 2027".</summary>
        public static string PeriodLabel(DateOnly start, DateOnly end)
        {
            var c = CultureInfo.InvariantCulture;
            if (start.Year == end.Year && start.Month == end.Month) return end.ToString("MMMM yyyy", c);
            if (start.Year == end.Year) return start.ToString("MMMM", c) + " to " + end.ToString("MMMM yyyy", c);
            return start.ToString("MMMM yyyy", c) + " to " + end.ToString("MMMM yyyy", c);
        }

        /// <summary>The period of a payment as text; payments made before periods existed give the fallback.</summary>
        public static string PeriodLabel(Payment payment, string fallback = "")
            => payment.PeriodStart != null && payment.PeriodEnd != null
                ? PeriodLabel(payment.PeriodStart.Value, payment.PeriodEnd.Value)
                : fallback;

        /// <summary>The Monday after the given date (a Monday gives the Monday a week later).</summary>
        public static DateOnly FirstDayOfNextWeek(DateOnly date)
        {
            var daysSinceMonday = ((int)date.DayOfWeek + 6) % 7;
            return date.AddDays(7 - daysSinceMonday);
        }

        /// <summary>Every class of the weekly lessons between two dates (both included), in date and time order.</summary>
        public static IReadOnlyList<ClassSession> Sessions(IEnumerable<LessonInput> lessons, DateOnly from, DateOnly to)
        {
            var weekly = lessons.ToList();
            var sessions = new List<ClassSession>();

            for (var date = from; date <= to; date = date.AddDays(1))
            {
                foreach (var lesson in weekly.Where(l => l.Day == date.DayOfWeek).OrderBy(l => l.StartMinute))
                {
                    sessions.Add(new ClassSession(date, lesson.StartMinute, lesson.DurationMinutes));
                }
            }

            return sessions;
        }

        /// <summary>
        /// The first charge of an enrollment. Classes start the week after the enrollment; the first class is the first
        /// lesson of that week. The charge covers the classes from then to the end of that class's calendar month,
        /// so when the first class is in the next month, that month is charged.
        /// </summary>
        public static BillingPeriod FirstPeriod(DateOnly enrolledOn, IEnumerable<LessonInput> lessons)
        {
            var weekly = lessons.ToList();

            if (weekly.Count == 0)
            {
                throw new ArgumentException("An enrollment needs at least one weekly lesson.", nameof(lessons));
            }

            var startOfClasses = FirstDayOfNextWeek(enrolledOn);
            var firstClass = Sessions(weekly, startOfClasses, startOfClasses.AddDays(6))[0].Date;
            var monthEnd = EndOfMonth(firstClass);

            return new BillingPeriod(firstClass, monthEnd, Sessions(weekly, firstClass, monthEnd));
        }

        public static DateOnly EndOfMonth(DateOnly date)
            => new(date.Year, date.Month, DateTime.DaysInMonth(date.Year, date.Month));
    }

    /// <summary>Dates as the school sees them: Winnipeg time.</summary>
    public static class WinnipegTime
    {
        private static readonly TimeZoneInfo Zone = FindZone();

        private static TimeZoneInfo FindZone()
        {
            // "America/Winnipeg" on Linux and macOS (and on Windows with ICU); "Central Standard Time" is the Windows name.
            foreach (var id in new[] { "America/Winnipeg", "Central Standard Time" })
            {
                try
                {
                    return TimeZoneInfo.FindSystemTimeZoneById(id);
                }
                catch (TimeZoneNotFoundException)
                {
                }
            }

            throw new InvalidOperationException("The Winnipeg time zone was not found on this computer.");
        }

        public static DateOnly DateOf(DateTimeOffset moment)
            => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(moment, Zone).DateTime);
    }
}
