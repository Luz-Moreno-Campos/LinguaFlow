using Linguaflow.DAL;
using LinguaFlow.Models;

namespace LinguaFlow.BLL
{
    /// <summary>A lesson as picked in a form, before it is checked.</summary>
    public record LessonInput(DayOfWeek Day, int StartMinute, int DurationMinutes);

    /// <summary>
    /// Which times of a tutor's weekly schedule are free, and whether the lessons a student picked fit:
    /// each lesson must be 1, 1.5 or 2 hours, start on the hour or half hour, fit inside the tutor's schedule,
    /// and not overlap another lesson of that tutor (a cancelled enrollment frees its times).
    /// </summary>
    public class LessonBookingService
    {
        private readonly TutorAvailabilityRepository _availability;
        private readonly EnrollmentRepository _enrollments;

        public LessonBookingService(TutorAvailabilityRepository availability, EnrollmentRepository enrollments)
        {
            _availability = availability;
            _enrollments = enrollments;
        }

        /// <summary>The tutor's schedule minus the lessons already booked, Monday first.</summary>
        public List<FreeInterval> GetFreeIntervals(int tutorId)
        {
            var booked = _enrollments.GetBookedLessons(tutorId);
            var free = new List<FreeInterval>();

            foreach (var block in _availability.GetByTutor(tutorId))
            {
                var start = block.StartMinute;

                foreach (var lesson in booked
                             .Where(l => l.Day == block.Day && l.EndMinute > block.StartMinute && l.StartMinute < block.EndMinute)
                             .OrderBy(l => l.StartMinute))
                {
                    if (lesson.StartMinute > start)
                    {
                        free.Add(new FreeInterval(block.Day, start, lesson.StartMinute));
                    }

                    start = Math.Max(start, lesson.EndMinute);
                }

                if (start < block.EndMinute)
                {
                    free.Add(new FreeInterval(block.Day, start, block.EndMinute));
                }
            }

            return free;
        }

        /// <summary>
        /// Checks every lesson and returns every problem found (an empty list means the lessons can be booked).
        /// A student cannot have two lessons at the same time, even with different tutors. When an existing enrollment is
        /// being checked (reactivated), pass its id so its own lessons are not counted as taken.
        /// </summary>
        public IReadOnlyList<string> Check(int tutorId, IEnumerable<LessonInput> lessons, int studentId, int? exceptEnrollmentId = null)
        {
            var errors = new List<string>();
            var blocks = _availability.GetByTutor(tutorId);
            var booked = _enrollments.GetBookedLessons(tutorId, exceptEnrollmentId);
            var own = _enrollments.GetStudentLessons(studentId, exceptEnrollmentId);
            var accepted = new List<LessonInput>();
            var count = 0;

            foreach (var lesson in lessons)
            {
                count++;

                if (!Enum.IsDefined(typeof(DayOfWeek), lesson.Day))
                {
                    errors.Add("Choose a day for every lesson.");
                    continue;
                }

                if (!WeeklySchedule.LessonDurations.Contains(lesson.DurationMinutes))
                {
                    errors.Add($"{lesson.Day}: a lesson lasts 1, 1.5 or 2 hours.");
                    continue;
                }

                var end = lesson.StartMinute + lesson.DurationMinutes;
                var text = $"{lesson.Day} {WeeklySchedule.FormatTime(lesson.StartMinute)} to {WeeklySchedule.FormatTime(end)}";

                if (lesson.StartMinute < 0 || end > WeeklySchedule.MinutesPerDay
                    || lesson.StartMinute % WeeklySchedule.StepMinutes != 0)
                {
                    errors.Add($"{text}: a lesson starts on the hour or the half hour.");
                    continue;
                }

                if (!blocks.Any(b => b.Day == lesson.Day && b.StartMinute <= lesson.StartMinute && b.EndMinute >= end))
                {
                    errors.Add($"{text} is outside the tutor's schedule.");
                    continue;
                }

                if (own.Any(o => o.Day == lesson.Day && Overlaps(o.StartMinute, o.EndMinute, lesson.StartMinute, end)))
                {
                    errors.Add($"{text}: you already have another lesson at this time.");
                    continue;
                }

                if (booked.Any(b => b.Day == lesson.Day && Overlaps(b.StartMinute, b.EndMinute, lesson.StartMinute, end)))
                {
                    errors.Add($"{text} is already booked by another student.");
                    continue;
                }

                if (accepted.Any(a => a.Day == lesson.Day
                                      && Overlaps(a.StartMinute, a.StartMinute + a.DurationMinutes, lesson.StartMinute, end)))
                {
                    errors.Add($"{text} overlaps another lesson you picked.");
                    continue;
                }

                accepted.Add(lesson);
            }

            if (count == 0)
            {
                errors.Add("Choose at least one lesson time.");
            }

            return errors;
        }

        private static bool Overlaps(int startA, int endA, int startB, int endB) => startA < endB && startB < endA;
    }
}
