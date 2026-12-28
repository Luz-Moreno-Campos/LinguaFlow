using LinguaFlow.BLL;
using LinguaFlow.Models;
using Microsoft.EntityFrameworkCore;

namespace LinguaFlow.Tests
{
    public class EnrollmentServiceTests
    {
        [Fact]
        public void Enroll_CreatesAPendingEnrollmentWithPaymentAndTutorFee()
        {
            using var db = new TestDatabase();

            var result = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id));

            Assert.True(result.Succeeded);

            var saved = db.Enrollments.GetById(result.Enrollment!.Id);
            Assert.Equal(EnrollmentStatus.PendingConfirmation, saved.Status);
            Assert.Equal(224m, saved.FirstPayment!.Amount);
            Assert.Equal(200m, saved.FirstPayment!.Subtotal);
            Assert.Equal(10m, saved.FirstPayment!.GstAmount);
            Assert.Equal(14m, saved.FirstPayment!.RstAmount);
            Assert.Equal("Pending", saved.FirstPayment!.Status);
            Assert.Equal(120m, saved.TutorFees.Single().FeeAmount);
            Assert.Equal(db.Claire.Id, saved.TutorFees.Single().TutorId);
        }

        [Fact]
        public void Enroll_TutorFeeIsRoundedToCents()
        {
            using var db = new TestDatabase();

            var result = db.Enrollments.Enroll(db.Ana.Id, db.Travel.Id, db.Claire.Id, db.Lessons(db.Claire.Id));

            // 100.55 x 0.60 = 60.33 (the fee is a share of the price before tax)
            var saved = db.Enrollments.GetById(result.Enrollment!.Id);
            Assert.Equal(60.33m, saved.TutorFees.Single().FeeAmount);
        }

        [Fact]
        public void Enroll_StoresTheDateInUtc()
        {
            using var db = new TestDatabase();

            var result = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id));

            Assert.Equal(db.Clock.GetUtcNow().UtcDateTime, result.Enrollment!.EnrollmentDate);
            Assert.Equal(DateTimeKind.Utc, result.Enrollment.EnrollmentDate.Kind);
        }

        [Fact]
        public void Enroll_UnknownCourse_ReturnsCourseNotFound()
        {
            using var db = new TestDatabase();

            var result = db.Enrollments.Enroll(db.Ana.Id, 9999, db.Claire.Id, db.Lessons(db.Claire.Id));

            Assert.Equal(EnrollmentError.CourseNotFound, result.Error);
            Assert.Empty(db.Enrollments.GetAll());
        }

        [Fact]
        public void Enroll_UnknownTutor_ReturnsTutorNotFound()
        {
            using var db = new TestDatabase();

            var result = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, 9999, new List<LessonInput>());

            Assert.Equal(EnrollmentError.TutorNotFound, result.Error);
            Assert.Empty(db.Enrollments.GetAll());
        }

        [Fact]
        public void Enroll_SameCourseAndTutorTwice_ReturnsAlreadyEnrolled()
        {
            using var db = new TestDatabase();
            db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id));

            var second = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id));

            Assert.Equal(EnrollmentError.AlreadyEnrolled, second.Error);
            Assert.Single(db.Enrollments.GetAll());
        }

        [Fact]
        public void Enroll_SameCourseWithAnotherTutor_IsAllowed()
        {
            using var db = new TestDatabase();
            db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id));

            // A different time: one student cannot have two lessons at the same time.
            var second = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Julien.Id, new[] { new LessonInput(DayOfWeek.Tuesday, 600, 60) });

            Assert.True(second.Succeeded);
            Assert.Equal(2, db.Enrollments.GetAll().Count);
        }

        [Fact]
        public void Enroll_AnotherStudentInTheSameCourseAndTutor_IsAllowed()
        {
            using var db = new TestDatabase();
            db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id));

            var second = db.Enrollments.Enroll(db.Ben.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id));

            Assert.True(second.Succeeded);
        }

        [Fact]
        public void Enroll_AfterCancelling_CreatesANewEnrollment()
        {
            using var db = new TestDatabase();
            var first = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id));
            db.Enrollments.CancelByStudent(db.Ana.Id, first.Enrollment!.Id);

            var again = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id));

            Assert.True(again.Succeeded);
            Assert.Equal(2, db.Enrollments.GetAll().Count);
            Assert.Contains(db.Enrollments.GetAll(), e => e.Status == EnrollmentStatus.Cancelled);
        }

        [Fact]
        public void Database_RefusesTwoActiveEnrollmentsEvenIfTheServiceIsBypassed()
        {
            using var db = new TestDatabase();
            db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id));

            db.Context.Enrollments.Add(new Enrollment
            {
                StudentId = db.Ana.Id,
                CourseId = db.Business.Id,
                TutorId = db.Claire.Id,
                Status = EnrollmentStatus.PendingConfirmation
            });

            Assert.Throws<DbUpdateException>(() => db.Context.SaveChanges());
        }

        [Fact]
        public void CancelByStudent_StudentCancelsOwnPendingEnrollment()
        {
            using var db = new TestDatabase();
            var enrollment = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id)).Enrollment!;

            var outcome = db.Enrollments.CancelByStudent(db.Ana.Id, enrollment.Id);

            Assert.Equal(CancelOutcome.Updated, outcome);
            Assert.Equal(EnrollmentStatus.Cancelled, db.Enrollments.GetById(enrollment.Id).Status);
        }

        [Fact]
        public void CancelByStudent_AnotherStudentsEnrollment_IsNotFoundAndUnchanged()
        {
            using var db = new TestDatabase();
            var enrollment = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id)).Enrollment!;

            var outcome = db.Enrollments.CancelByStudent(db.Ben.Id, enrollment.Id);

            Assert.Equal(CancelOutcome.NotFound, outcome);
            Assert.Equal(EnrollmentStatus.PendingConfirmation, db.Enrollments.GetById(enrollment.Id).Status);
        }

        [Fact]
        public void CancelByStudent_UnknownEnrollment_IsNotFound()
        {
            using var db = new TestDatabase();

            Assert.Equal(CancelOutcome.NotFound, db.Enrollments.CancelByStudent(db.Ana.Id, 9999));
        }

        [Fact]
        public void CancelByStudent_AlreadyConfirmed_IsNotPending()
        {
            using var db = new TestDatabase();
            var enrollment = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id)).Enrollment!;
            db.Payments.MarkAsPaid(enrollment.FirstPayment!.Id, "E-transfer");

            // The admin recorded the payment, so the enrollment is confirmed and the student cannot cancel it here.
            var outcome = db.Enrollments.CancelByStudent(db.Ana.Id, enrollment.Id);

            Assert.Equal(CancelOutcome.NotPending, outcome);
            Assert.Equal(EnrollmentStatus.Confirmed, db.Enrollments.GetById(enrollment.Id).Status);
        }

        [Fact]
        public void CancelByStudent_OldPendingTextWithASpace_IsStillPending()
        {
            using var db = new TestDatabase();
            var enrollment = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id)).Enrollment!;
            db.Context.Enrollments.Find(enrollment.Id)!.Status = "Pending Confirmation";
            db.Context.SaveChanges();

            var outcome = db.Enrollments.CancelByStudent(db.Ana.Id, enrollment.Id);

            Assert.Equal(CancelOutcome.Updated, outcome);
        }

        [Theory]
        [InlineData(EnrollmentStatus.Confirmed)]
        [InlineData(EnrollmentStatus.Active)]
        [InlineData(EnrollmentStatus.Cancelled)]
        public void ChangeStatusByAdmin_AcceptsEveryValidStatus_AndLogsIt(string status)
        {
            using var db = new TestDatabase();
            var enrollment = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id)).Enrollment!;

            var outcome = db.Enrollments.ChangeStatusByAdmin(enrollment.Id, status, "  Student paid in person  ", "admin@linguaflow.com");

            Assert.Equal(StatusChangeOutcome.Updated, outcome);
            var saved = db.Enrollments.GetById(enrollment.Id);
            Assert.Equal(status, saved.Status);
            var log = Assert.Single(saved.StatusChanges);
            Assert.Equal(EnrollmentStatus.PendingConfirmation, log.FromStatus);
            Assert.Equal(status, log.ToStatus);
            Assert.Equal("Student paid in person", log.Reason);
            Assert.Equal("admin@linguaflow.com", log.ChangedBy);
            Assert.True(log.ChangedAt > DateTime.UtcNow.AddMinutes(-1));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void ChangeStatusByAdmin_WithoutAReason_ChangesNothingAndLogsNothing(string? reason)
        {
            using var db = new TestDatabase();
            var enrollment = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id)).Enrollment!;

            var outcome = db.Enrollments.ChangeStatusByAdmin(enrollment.Id, EnrollmentStatus.Confirmed, reason, "admin@linguaflow.com");

            Assert.Equal(StatusChangeOutcome.ReasonRequired, outcome);
            var saved = db.Enrollments.GetById(enrollment.Id);
            Assert.Equal(EnrollmentStatus.PendingConfirmation, saved.Status);
            Assert.Empty(saved.StatusChanges);
        }

        [Fact]
        public void ChangeStatusByAdmin_ATooLongReason_IsRefused()
        {
            using var db = new TestDatabase();
            var enrollment = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id)).Enrollment!;

            var outcome = db.Enrollments.ChangeStatusByAdmin(
                enrollment.Id, EnrollmentStatus.Confirmed, new string('x', EnrollmentService.MaxReasonLength + 1), "a@b.com");

            Assert.Equal(StatusChangeOutcome.ReasonRequired, outcome);
        }

        [Theory]
        [InlineData("Hacked")]
        [InlineData("")]
        [InlineData("confirmed")]
        public void ChangeStatusByAdmin_RejectsInvalidStatusesAndKeepsTheOldOne(string status)
        {
            using var db = new TestDatabase();
            var enrollment = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id)).Enrollment!;

            Assert.Equal(StatusChangeOutcome.InvalidStatus, db.Enrollments.ChangeStatusByAdmin(enrollment.Id, status, "why", "a@b.com"));
            var saved = db.Enrollments.GetById(enrollment.Id);
            Assert.Equal(EnrollmentStatus.PendingConfirmation, saved.Status);
            Assert.Empty(saved.StatusChanges);
        }

        [Fact]
        public void ChangeStatusByAdmin_SameStatus_IsUnchangedAndNotLogged()
        {
            using var db = new TestDatabase();
            var enrollment = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id)).Enrollment!;

            var outcome = db.Enrollments.ChangeStatusByAdmin(enrollment.Id, EnrollmentStatus.PendingConfirmation, "why", "a@b.com");

            Assert.Equal(StatusChangeOutcome.Unchanged, outcome);
            Assert.Empty(db.Enrollments.GetById(enrollment.Id).StatusChanges);
        }

        [Fact]
        public void ChangeStatusByAdmin_UnknownEnrollment_IsNotFound()
        {
            using var db = new TestDatabase();

            Assert.Equal(StatusChangeOutcome.NotFound,
                db.Enrollments.ChangeStatusByAdmin(9999, EnrollmentStatus.Confirmed, "why", "a@b.com"));
        }

        [Fact]
        public void ChangeStatusByAdmin_KeepsTheWholeHistoryInOrder()
        {
            using var db = new TestDatabase();
            var enrollment = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id)).Enrollment!;

            db.Enrollments.ChangeStatusByAdmin(enrollment.Id, EnrollmentStatus.Confirmed, "paid in person", "a@b.com");
            db.Enrollments.ChangeStatusByAdmin(enrollment.Id, EnrollmentStatus.Cancelled, "student moved away", "c@d.com");

            var log = db.Enrollments.GetById(enrollment.Id).StatusChanges.OrderBy(c => c.Id).ToList();
            Assert.Equal(new[] { "paid in person", "student moved away" }, log.Select(c => c.Reason));
            Assert.Equal(new[] { "a@b.com", "c@d.com" }, log.Select(c => c.ChangedBy));
            Assert.Equal(EnrollmentStatus.Cancelled, db.Enrollments.GetById(enrollment.Id).Status);
        }

        [Fact]
        public void GetByStudentId_ReturnsOnlyThatStudentsEnrollments()
        {
            using var db = new TestDatabase();
            db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id));
            db.Enrollments.Enroll(db.Ben.Id, db.Travel.Id, db.Julien.Id, db.Lessons(db.Julien.Id));

            var anas = db.Enrollments.GetByStudentId(db.Ana.Id);

            Assert.Single(anas);
            Assert.Equal("Business", anas[0].Course.Title);
        }

        [Fact]
        public void Search_ByStudentAndByTutor_FindsTheRightEnrollments()
        {
            using var db = new TestDatabase();
            db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id));
            db.Enrollments.Enroll(db.Ben.Id, db.Travel.Id, db.Julien.Id, db.Lessons(db.Julien.Id));

            Assert.Single(db.Enrollments.SearchByStudent("Ana"));
            Assert.Single(db.Enrollments.SearchByTutor("Julien"));
            Assert.Empty(db.Enrollments.SearchByStudent("Nobody"));
            Assert.Equal(2, db.Enrollments.SearchByStudent("").Count);
        }

        [Fact]
        public void AdminMetrics_CountEverythingAndSumPaymentsAndFees()
        {
            using var db = new TestDatabase();
            db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id));
            db.Enrollments.Enroll(db.Ben.Id, db.Business.Id, db.Julien.Id, db.Lessons(db.Julien.Id));

            var metrics = db.Admin.GetAdminHomeMetrics();

            Assert.Equal(2, metrics.TotalTutors);
            Assert.Equal(2, metrics.TotalStudents);
            Assert.Equal(2, metrics.TotalEnrollments);
            Assert.Equal(448m, metrics.TotalPaymentsPending);   // 2 x (200 + 10 GST + 14 RST)
            Assert.Equal(0m, metrics.TotalPaymentsReceived);
            Assert.Equal(240m, metrics.TotalFeesPending);       // 2 x 60% of 200
        }
    }
}
