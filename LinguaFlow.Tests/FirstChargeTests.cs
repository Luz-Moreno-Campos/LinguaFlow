using LinguaFlow.BLL;
using LinguaFlow.Models;

namespace LinguaFlow.Tests
{
    /// <summary>
    /// What a new enrollment is charged. Classes start the Monday after the enrollment and the first payment covers the
    /// classes from the first one to the end of that calendar month. The business course costs $200 an hour in these tests.
    /// </summary>
    public class FirstChargeTests
    {
        private static LessonInput Lesson(DayOfWeek day, int hour = 10, int minutes = 60) => new(day, hour * 60, minutes);

        private static Enrollment EnrollOn(TestDatabase db, string winnipegMoment, Course course, params LessonInput[] lessons)
        {
            db.Clock.Set(DateTimeOffset.Parse(winnipegMoment));
            var result = db.Enrollments.Enroll(db.Ana.Id, course.Id, db.Claire.Id, lessons);
            Assert.True(result.Succeeded, string.Join("; ", result.LessonErrors));
            return db.Enrollments.GetById(result.Enrollment!.Id);
        }

        [Fact]
        public void FourMondaysLeftInTheMonth_AreChargedAsFourHours()
        {
            using var db = new TestDatabase();

            // Wednesday March 4, 2026: classes start Monday March 9, and March has Mondays 9, 16, 23 and 30.
            var enrollment = EnrollOn(db, "2026-03-04T12:00:00-06:00", db.Business, Lesson(DayOfWeek.Monday));

            Assert.Equal(new DateOnly(2026, 3, 9), enrollment.FirstClassDate);
            Assert.Equal(new DateOnly(2026, 3, 9), enrollment.FirstPayment!.PeriodStart);
            Assert.Equal(new DateOnly(2026, 3, 31), enrollment.FirstPayment!.PeriodEnd);
            Assert.Equal(4m, enrollment.FirstPayment!.Hours);
            Assert.Equal(200m, enrollment.FirstPayment!.HourlyRate);
            Assert.Equal(800m, enrollment.FirstPayment!.Subtotal);
            Assert.Equal(40m, enrollment.FirstPayment!.GstAmount);
            Assert.Equal(56m, enrollment.FirstPayment!.RstAmount);
            Assert.Equal(896m, enrollment.FirstPayment!.Amount);
            Assert.Equal(480m, enrollment.TutorFees.Single().FeeAmount);   // 60% of the price before tax
        }

        [Fact]
        public void AMonthWithFiveOfTheLessonDay_IsChargedFiveHours()
        {
            using var db = new TestDatabase();

            // Wednesday February 25, 2026: classes start Monday March 2, and March has five Mondays (2, 9, 16, 23, 30).
            var enrollment = EnrollOn(db, "2026-02-25T12:00:00-06:00", db.Business, Lesson(DayOfWeek.Monday));

            Assert.Equal(new DateOnly(2026, 3, 2), enrollment.FirstClassDate);
            Assert.Equal(5m, enrollment.FirstPayment!.Hours);
            Assert.Equal(1000m, enrollment.FirstPayment!.Subtotal);
        }

        [Fact]
        public void TheFirstClassIsTheFirstDayOfTheNextWeekThatTheStudentChose_NotTheMonday()
        {
            using var db = new TestDatabase();

            // Tuesday December 22, 2026: the next week starts Monday December 28, but the student only has Wednesdays and Fridays.
            var enrollment = EnrollOn(db, "2026-12-22T12:00:00-06:00", db.Business, Lesson(DayOfWeek.Friday), Lesson(DayOfWeek.Wednesday));

            Assert.Equal(new DateOnly(2026, 12, 30), enrollment.FirstClassDate);
            Assert.Equal(new DateOnly(2026, 12, 30), enrollment.FirstPayment!.PeriodStart);
            // Only Wednesday December 30 and Thursday... Friday January 1 is next month, so December has one class left.
            Assert.Equal(1m, enrollment.FirstPayment!.Hours);
        }

        [Fact]
        public void EnrollingOnThe20th_ChargesOnlyTheClassesLeftInThatMonth()
        {
            using var db = new TestDatabase();

            // Tuesday October 20, 2026: classes start Monday October 26, the only Monday left in October.
            var enrollment = EnrollOn(db, "2026-10-20T12:00:00-05:00", db.Business, Lesson(DayOfWeek.Monday));

            Assert.Equal(new DateOnly(2026, 10, 26), enrollment.FirstClassDate);
            Assert.Equal(1m, enrollment.FirstPayment!.Hours);
            Assert.Equal(new DateOnly(2026, 10, 31), enrollment.FirstPayment!.PeriodEnd);
        }

        [Fact]
        public void WhenTheNextWeekStartsInTheNextMonth_ThatMonthIsCharged()
        {
            using var db = new TestDatabase();

            // Tuesday December 29, 2026: classes start Monday January 4. January 2027 has Mondays 4, 11, 18 and 25.
            var enrollment = EnrollOn(db, "2026-12-29T12:00:00-06:00", db.Business, Lesson(DayOfWeek.Monday));

            Assert.Equal(new DateOnly(2027, 1, 4), enrollment.FirstClassDate);
            Assert.Equal(new DateOnly(2027, 1, 31), enrollment.FirstPayment!.PeriodEnd);
            Assert.Equal(4m, enrollment.FirstPayment!.Hours);
        }

        [Fact]
        public void LessonsOfDifferentLengthsAndDays_AreAddedUp()
        {
            using var db = new TestDatabase();

            // Mondays for 1.5 hours (4 classes) and Wednesdays for 2 hours (3 classes) from March 9, 2026.
            var enrollment = EnrollOn(db, "2026-03-04T12:00:00-06:00", db.Business,
                Lesson(DayOfWeek.Monday, 10, 90), Lesson(DayOfWeek.Wednesday, 14, 120));

            Assert.Equal(12m, enrollment.FirstPayment!.Hours);
            Assert.Equal(2400m, enrollment.FirstPayment!.Subtotal);
        }

        [Fact]
        public void TheSubtotalIsRoundedToCents()
        {
            using var db = new TestDatabase();

            // The travel course costs $100.55 an hour. Three Wednesdays (March 11, 18, 25) at 1.5 hours is 4.5 hours: 4.5 x 100.55 = 452.475, which rounds to 452.48.
            var enrollment = EnrollOn(db, "2026-03-04T12:00:00-06:00", db.Travel, Lesson(DayOfWeek.Wednesday, 10, 90));

            Assert.Equal(4.5m, enrollment.FirstPayment!.Hours);
            Assert.Equal(452.48m, enrollment.FirstPayment!.Subtotal);
            Assert.Equal(enrollment.FirstPayment!.Subtotal + enrollment.FirstPayment!.GstAmount + enrollment.FirstPayment!.RstAmount, enrollment.FirstPayment!.Amount);
        }

        [Fact]
        public void TheEnrollmentDateIsTheWinnipegDate_NotTheUtcDate()
        {
            using var db = new TestDatabase();

            // 3:00 am UTC on Wednesday December 23 is still Tuesday December 22 in Winnipeg: classes start December 28, not January 4.
            var enrollment = EnrollOn(db, "2026-12-23T03:00:00+00:00", db.Business, Lesson(DayOfWeek.Monday));

            Assert.Equal(new DateOnly(2026, 12, 28), enrollment.FirstClassDate);
        }

        [Fact]
        public void EnrollingOnAMonday_StartsTheClassesTheFollowingMonday()
        {
            using var db = new TestDatabase();

            // Monday March 2, 2026 at 10 am: the classes of that same day are NOT included; they start Monday March 9.
            var enrollment = EnrollOn(db, "2026-03-02T10:00:00-06:00", db.Business, Lesson(DayOfWeek.Monday));

            Assert.Equal(new DateOnly(2026, 3, 9), enrollment.FirstClassDate);
            Assert.Equal(4m, enrollment.FirstPayment!.Hours);   // Mondays 9, 16, 23 and 30
        }

        [Fact]
        public void TheLessonsAreStoredWithTheEnrollment()
        {
            using var db = new TestDatabase();

            var enrollment = EnrollOn(db, "2026-03-04T12:00:00-06:00", db.Business, Lesson(DayOfWeek.Monday, 10, 90));

            var lesson = Assert.Single(enrollment.Lessons);
            Assert.Equal((DayOfWeek.Monday, 600, 90), (lesson.Day, lesson.StartMinute, lesson.DurationMinutes));
        }
    }
}
