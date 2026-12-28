using LinguaFlow.BLL;
using LinguaFlow.Models;

namespace LinguaFlow.Tests
{
    /// <summary>
    /// The lessons a student picks. In these tests both tutors teach Monday to Friday, 9:00 am (540) to 5:00 pm (1020).
    /// </summary>
    public class LessonBookingTests
    {
        private static LessonInput Lesson(DayOfWeek day, int startHour, int durationMinutes, int startMinute = 0)
            => new(day, startHour * 60 + startMinute, durationMinutes);

        private static EnrollResult EnrollAna(TestDatabase db, params LessonInput[] lessons)
            => db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, lessons);

        private static EnrollResult EnrollBen(TestDatabase db, params LessonInput[] lessons)
            => db.Enrollments.Enroll(db.Ben.Id, db.Business.Id, db.Claire.Id, lessons);

        [Fact]
        public void Enroll_SavesThePickedLessonsOnTheEnrollment()
        {
            using var db = new TestDatabase();

            var result = EnrollAna(db, Lesson(DayOfWeek.Monday, 10, 90), Lesson(DayOfWeek.Thursday, 14, 60, 30));

            Assert.True(result.Succeeded);
            var lessons = db.Enrollments.GetById(result.Enrollment!.Id).Lessons.OrderBy(l => l.Day).ToList();
            Assert.Equal(2, lessons.Count);
            Assert.Equal((DayOfWeek.Monday, 600, 90), (lessons[0].Day, lessons[0].StartMinute, lessons[0].DurationMinutes));
            Assert.Equal((DayOfWeek.Thursday, 870, 60), (lessons[1].Day, lessons[1].StartMinute, lessons[1].DurationMinutes));
        }

        [Fact]
        public void Enroll_WithoutLessons_IsRefused_AndCreatesNothing()
        {
            using var db = new TestDatabase();

            var result = EnrollAna(db);

            Assert.Equal(EnrollmentError.InvalidLessons, result.Error);
            Assert.Contains("Choose at least one lesson time", Assert.Single(result.LessonErrors));
            Assert.Empty(db.Enrollments.GetAll());
            Assert.Empty(db.Payments.GetAll());
        }

        [Theory]
        [InlineData(60)]
        [InlineData(90)]
        [InlineData(120)]
        public void Enroll_AcceptsLessonsOf1_1Point5Or2Hours(int minutes)
        {
            using var db = new TestDatabase();

            Assert.True(EnrollAna(db, Lesson(DayOfWeek.Monday, 10, minutes)).Succeeded);
        }

        [Theory]
        [InlineData(30)]
        [InlineData(45)]
        [InlineData(150)]
        [InlineData(180)]
        public void Enroll_RefusesOtherLessonLengths(int minutes)
        {
            using var db = new TestDatabase();

            var result = EnrollAna(db, Lesson(DayOfWeek.Monday, 10, minutes));

            Assert.Equal(EnrollmentError.InvalidLessons, result.Error);
            Assert.Contains("1, 1.5 or 2 hours", Assert.Single(result.LessonErrors));
            Assert.Empty(db.Enrollments.GetAll());
        }

        [Fact]
        public void Enroll_RefusesAStartThatIsNotOnTheHourOrHalfHour()
        {
            using var db = new TestDatabase();

            var result = EnrollAna(db, new LessonInput(DayOfWeek.Monday, 615, 60));

            Assert.Contains("hour or the half hour", Assert.Single(result.LessonErrors));
        }

        [Fact]
        public void Enroll_AcceptsAHalfHourStart()
        {
            using var db = new TestDatabase();

            Assert.True(EnrollAna(db, Lesson(DayOfWeek.Monday, 10, 60, 30)).Succeeded);
        }

        [Theory]
        [InlineData(DayOfWeek.Saturday, 10, 0)]   // the tutor does not teach on Saturday
        [InlineData(DayOfWeek.Monday, 8, 0)]      // starts before 9:00 am
        [InlineData(DayOfWeek.Monday, 16, 30)]    // 4:30 pm to 5:30 pm ends after 5:00 pm
        [InlineData(DayOfWeek.Monday, 8, 30)]     // 8:30 am to 9:30 am starts before the schedule
        public void Enroll_RefusesALessonOutsideTheTutorsSchedule(DayOfWeek day, int hour, int minute)
        {
            using var db = new TestDatabase();

            var result = EnrollAna(db, Lesson(day, hour, 60, minute));

            Assert.Equal(EnrollmentError.InvalidLessons, result.Error);
            Assert.Contains("outside the tutor's schedule", Assert.Single(result.LessonErrors));
        }

        [Theory]
        [InlineData(9, 0)]     // the first hour of the schedule
        [InlineData(16, 0)]    // the last hour: 4:00 pm to 5:00 pm
        public void Enroll_AcceptsALessonThatTouchesTheEdgesOfTheSchedule(int hour, int minute)
        {
            using var db = new TestDatabase();

            Assert.True(EnrollAna(db, Lesson(DayOfWeek.Monday, hour, 60, minute)).Succeeded);
        }

        [Fact]
        public void Enroll_RefusesATimeAnotherStudentAlreadyBooked_AndSaysWhich()
        {
            using var db = new TestDatabase();
            Assert.True(EnrollAna(db, Lesson(DayOfWeek.Monday, 10, 60)).Succeeded);

            var result = EnrollBen(db, Lesson(DayOfWeek.Monday, 10, 60));

            Assert.Equal(EnrollmentError.InvalidLessons, result.Error);
            Assert.Equal("Monday 10:00 am to 11:00 am is already booked by another student.", Assert.Single(result.LessonErrors));
            Assert.Single(db.Enrollments.GetAll());
        }

        [Theory]
        [InlineData(9, 30)]    // 9:30 to 10:30 overlaps the start of 10:00 to 11:00
        [InlineData(10, 30)]   // 10:30 to 11:30 overlaps the end
        public void Enroll_RefusesAPartialOverlapWithABookedLesson(int hour, int minute)
        {
            using var db = new TestDatabase();
            Assert.True(EnrollAna(db, Lesson(DayOfWeek.Monday, 10, 60)).Succeeded);

            var result = EnrollBen(db, Lesson(DayOfWeek.Monday, hour, 60, minute));

            Assert.Equal(EnrollmentError.InvalidLessons, result.Error);
        }

        [Fact]
        public void Enroll_AcceptsALessonRightBeforeOrAfterABookedOne()
        {
            using var db = new TestDatabase();
            Assert.True(EnrollAna(db, Lesson(DayOfWeek.Monday, 10, 60)).Succeeded);

            Assert.True(EnrollBen(db, Lesson(DayOfWeek.Monday, 9, 60), Lesson(DayOfWeek.Monday, 11, 60)).Succeeded);
        }

        [Fact]
        public void Enroll_TheSameTimeWithAnotherTutorIsFree()
        {
            using var db = new TestDatabase();
            Assert.True(EnrollAna(db, Lesson(DayOfWeek.Monday, 10, 60)).Succeeded);

            var result = db.Enrollments.Enroll(db.Ben.Id, db.Business.Id, db.Julien.Id, new[] { Lesson(DayOfWeek.Monday, 10, 60) });

            Assert.True(result.Succeeded);
        }

        [Fact]
        public void ACancelledEnrollmentFreesItsTimes()
        {
            using var db = new TestDatabase();
            var first = EnrollAna(db, Lesson(DayOfWeek.Monday, 10, 60));
            Assert.Equal(EnrollmentError.InvalidLessons, EnrollBen(db, Lesson(DayOfWeek.Monday, 10, 60)).Error);

            db.Enrollments.CancelByStudent(db.Ana.Id, first.Enrollment!.Id);

            Assert.True(EnrollBen(db, Lesson(DayOfWeek.Monday, 10, 60)).Succeeded);
        }

        [Fact]
        public void AnEnrollmentWaitingForPayment_HoldsItsTimes()
        {
            using var db = new TestDatabase();
            var first = EnrollAna(db, Lesson(DayOfWeek.Monday, 10, 60));
            Assert.Equal(EnrollmentStatus.PendingConfirmation, db.Enrollments.GetById(first.Enrollment!.Id).Status);

            Assert.Equal(EnrollmentError.InvalidLessons, EnrollBen(db, Lesson(DayOfWeek.Monday, 10, 60)).Error);
        }

        [Fact]
        public void Enroll_RefusesTwoLessonsOfTheSameEnrollmentThatOverlap()
        {
            using var db = new TestDatabase();

            var result = EnrollAna(db, Lesson(DayOfWeek.Monday, 10, 90), Lesson(DayOfWeek.Monday, 11, 60));

            Assert.Equal(EnrollmentError.InvalidLessons, result.Error);
            Assert.Contains("overlaps another lesson you picked", Assert.Single(result.LessonErrors));
        }

        [Fact]
        public void Enroll_AcceptsSeveralLessonsOnDifferentDaysAndTimes()
        {
            using var db = new TestDatabase();

            var result = EnrollAna(db,
                Lesson(DayOfWeek.Monday, 10, 60), Lesson(DayOfWeek.Monday, 14, 120), Lesson(DayOfWeek.Wednesday, 10, 90));

            Assert.True(result.Succeeded);
            Assert.Equal(3, db.Enrollments.GetById(result.Enrollment!.Id).Lessons.Count);
        }

        [Fact]
        public void Enroll_ReportsEveryProblemAtOnce_AndSavesNothing()
        {
            using var db = new TestDatabase();

            var result = EnrollAna(db,
                Lesson(DayOfWeek.Saturday, 10, 60),
                Lesson(DayOfWeek.Monday, 10, 45),
                Lesson(DayOfWeek.Tuesday, 10, 60));   // this one is fine, but the others are not

            Assert.Equal(2, result.LessonErrors.Count);
            Assert.Empty(db.Enrollments.GetAll());
        }

        [Fact]
        public void FreeIntervals_WithNoBookings_IsTheWholeSchedule()
        {
            using var db = new TestDatabase();

            var free = db.Booking.GetFreeIntervals(db.Claire.Id);

            Assert.Equal(5, free.Count);
            Assert.All(free, f => { Assert.Equal(540, f.StartMinute); Assert.Equal(1020, f.EndMinute); });
        }

        [Fact]
        public void FreeIntervals_ASplitInTheMiddle_LeavesTwoPieces()
        {
            using var db = new TestDatabase();
            EnrollAna(db, Lesson(DayOfWeek.Monday, 12, 120));

            var monday = db.Booking.GetFreeIntervals(db.Claire.Id).Where(f => f.Day == DayOfWeek.Monday).ToList();

            Assert.Equal(new[] { (540, 720), (840, 1020) }, monday.Select(f => (f.StartMinute, f.EndMinute)).ToArray());
        }

        [Fact]
        public void FreeIntervals_ALessonAtTheStartOrEnd_TrimsTheSchedule()
        {
            using var db = new TestDatabase();
            EnrollAna(db, Lesson(DayOfWeek.Monday, 9, 60), Lesson(DayOfWeek.Monday, 16, 60));

            var monday = db.Booking.GetFreeIntervals(db.Claire.Id).Single(f => f.Day == DayOfWeek.Monday);

            Assert.Equal((600, 960), (monday.StartMinute, monday.EndMinute));
        }

        [Fact]
        public void FreeIntervals_ADayThatIsFullyBooked_HasNoFreeTime()
        {
            using var db = new TestDatabase();
            EnrollAna(db, Lesson(DayOfWeek.Monday, 9, 120), Lesson(DayOfWeek.Monday, 11, 120), Lesson(DayOfWeek.Monday, 13, 120), Lesson(DayOfWeek.Monday, 15, 120));

            Assert.DoesNotContain(db.Booking.GetFreeIntervals(db.Claire.Id), f => f.Day == DayOfWeek.Monday);
        }

        [Fact]
        public void FreeIntervals_IgnoreCancelledEnrollments()
        {
            using var db = new TestDatabase();
            var enrollment = EnrollAna(db, Lesson(DayOfWeek.Monday, 10, 60));
            db.Enrollments.CancelByStudent(db.Ana.Id, enrollment.Enrollment!.Id);

            var monday = db.Booking.GetFreeIntervals(db.Claire.Id).Single(f => f.Day == DayOfWeek.Monday);

            Assert.Equal((540, 1020), (monday.StartMinute, monday.EndMinute));
        }

        private static EnrollResult EnrollAnaWithJulien(TestDatabase db, params LessonInput[] lessons)
            => db.Enrollments.Enroll(db.Ana.Id, db.Travel.Id, db.Julien.Id, lessons);

        [Fact]
        public void Enroll_TheSameTimeWithAnotherTutor_IsRefused_AndCreatesNothing()
        {
            using var db = new TestDatabase();
            Assert.True(EnrollAna(db, Lesson(DayOfWeek.Monday, 10, 60)).Succeeded);

            // Monday 10:30 to 11:30 overlaps Monday 10:00 to 11:00, even though the tutor is a different one.
            var result = EnrollAnaWithJulien(db, Lesson(DayOfWeek.Monday, 10, 60, 30));

            Assert.Equal(EnrollmentError.InvalidLessons, result.Error);
            Assert.Equal("Monday 10:30 am to 11:30 am: you already have another lesson at this time.", Assert.Single(result.LessonErrors));
            Assert.Single(db.Enrollments.GetAll());
        }

        [Fact]
        public void Enroll_ALessonThatOnlyTouchesAnotherOneOfTheStudent_IsAccepted()
        {
            using var db = new TestDatabase();
            Assert.True(EnrollAna(db, Lesson(DayOfWeek.Monday, 10, 60)).Succeeded);

            Assert.True(EnrollAnaWithJulien(db, Lesson(DayOfWeek.Monday, 11, 60)).Succeeded);
        }

        [Fact]
        public void Enroll_TheSameTimeAsACancelledLessonOfTheStudent_IsAccepted()
        {
            using var db = new TestDatabase();
            var first = EnrollAna(db, Lesson(DayOfWeek.Monday, 10, 60));
            db.Enrollments.CancelByStudent(db.Ana.Id, first.Enrollment!.Id);

            Assert.True(EnrollAnaWithJulien(db, Lesson(DayOfWeek.Monday, 10, 60)).Succeeded);
        }

        [Fact]
        public void Enroll_AnotherStudentCanHaveTheSameTimeWithAnotherTutor()
        {
            using var db = new TestDatabase();
            Assert.True(EnrollAna(db, Lesson(DayOfWeek.Monday, 10, 60)).Succeeded);

            Assert.True(db.Enrollments.Enroll(db.Ben.Id, db.Travel.Id, db.Julien.Id, new[] { Lesson(DayOfWeek.Monday, 10, 60) }).Succeeded);
        }

        [Fact]
        public void BringingBackACancelledEnrollment_WhenItsTimesAreFree_Works()
        {
            using var db = new TestDatabase();
            var enrollment = EnrollAna(db, Lesson(DayOfWeek.Monday, 10, 60)).Enrollment!;
            db.Enrollments.CancelByStudent(db.Ana.Id, enrollment.Id);

            var outcome = db.Enrollments.ChangeStatusByAdmin(enrollment.Id, EnrollmentStatus.Confirmed, "Student asked to come back", "admin@linguaflow.com");

            Assert.Equal(StatusChangeOutcome.Updated, outcome);
            Assert.Equal(EnrollmentStatus.Confirmed, db.Enrollments.GetById(enrollment.Id).Status);
        }

        [Fact]
        public void BringingBackACancelledEnrollment_WhenAnotherStudentTookItsTimes_IsRefused_AndChangesNothing()
        {
            using var db = new TestDatabase();
            var enrollment = EnrollAna(db, Lesson(DayOfWeek.Monday, 10, 60)).Enrollment!;
            db.Enrollments.CancelByStudent(db.Ana.Id, enrollment.Id);
            Assert.True(EnrollBen(db, Lesson(DayOfWeek.Monday, 10, 60)).Succeeded);

            var outcome = db.Enrollments.ChangeStatusByAdmin(enrollment.Id, EnrollmentStatus.Confirmed, "Student asked to come back", "admin@linguaflow.com");

            Assert.Equal(StatusChangeOutcome.TimesTaken, outcome);
            var after = db.Enrollments.GetById(enrollment.Id);
            Assert.Equal(EnrollmentStatus.Cancelled, after.Status);
            Assert.Empty(after.StatusChanges);
        }

        [Fact]
        public void BringingBackACancelledEnrollment_WhenTheStudentBookedThatTimeElsewhere_IsRefused()
        {
            using var db = new TestDatabase();
            var enrollment = EnrollAna(db, Lesson(DayOfWeek.Monday, 10, 60)).Enrollment!;
            db.Enrollments.CancelByStudent(db.Ana.Id, enrollment.Id);
            Assert.True(EnrollAnaWithJulien(db, Lesson(DayOfWeek.Monday, 10, 60)).Succeeded);

            var outcome = db.Enrollments.ChangeStatusByAdmin(enrollment.Id, EnrollmentStatus.Confirmed, "Student asked to come back", "admin@linguaflow.com");

            Assert.Equal(StatusChangeOutcome.TimesTaken, outcome);
        }

        [Fact]
        public void BringingBackACancelledEnrollment_WithoutLessons_StillWorks()
        {
            using var db = new TestDatabase();
            var enrollment = EnrollAna(db, Lesson(DayOfWeek.Monday, 10, 60)).Enrollment!;
            db.Enrollments.CancelByStudent(db.Ana.Id, enrollment.Id);
            // An enrollment made before lessons existed has none.
            db.Context.EnrollmentLessons.RemoveRange(db.Context.EnrollmentLessons.Where(l => l.EnrollmentId == enrollment.Id));
            db.Context.SaveChanges();
            db.Context.ChangeTracker.Clear();

            var outcome = db.Enrollments.ChangeStatusByAdmin(enrollment.Id, EnrollmentStatus.Confirmed, "Student asked to come back", "admin@linguaflow.com");

            Assert.Equal(StatusChangeOutcome.Updated, outcome);
        }

        [Theory]
        [InlineData(60, "1 hour")]
        [InlineData(90, "1.5 hours")]
        [InlineData(120, "2 hours")]
        public void FormatDuration_ReadsLikeAPerson(int minutes, string expected)
        {
            Assert.Equal(expected, WeeklySchedule.FormatDuration(minutes));
        }

        [Fact]
        public void FormatLesson_ShowsDayTimesAndLength()
        {
            Assert.Equal("Mondays, 10:00 am to 11:30 am (1.5 hours)", WeeklySchedule.FormatLesson(DayOfWeek.Monday, 600, 90));
        }
    }
}
