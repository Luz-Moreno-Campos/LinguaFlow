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

            var result = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id);

            Assert.True(result.Succeeded);

            var saved = db.Enrollments.GetById(result.Enrollment!.Id);
            Assert.Equal(EnrollmentStatus.PendingConfirmation, saved.Status);
            Assert.Equal(224m, saved.Payment.Amount);
            Assert.Equal(200m, saved.Payment.Subtotal);
            Assert.Equal(10m, saved.Payment.GstAmount);
            Assert.Equal(14m, saved.Payment.RstAmount);
            Assert.Equal("Pending", saved.Payment.Status);
            Assert.Equal(120m, saved.TutorFee.FeeAmount);
            Assert.Equal(db.Claire.Id, saved.TutorFee.TutorId);
        }

        [Fact]
        public void Enroll_TutorFeeIsRoundedToCents()
        {
            using var db = new TestDatabase();

            var result = db.Enrollments.Enroll(db.Ana.Id, db.Travel.Id, db.Claire.Id);

            // 100.55 x 0.60 = 60.33 (the fee is a share of the price before tax)
            var saved = db.Enrollments.GetById(result.Enrollment!.Id);
            Assert.Equal(60.33m, saved.TutorFee.FeeAmount);
        }

        [Fact]
        public void Enroll_StoresTheDateInUtc()
        {
            using var db = new TestDatabase();
            var before = DateTime.UtcNow.AddMinutes(-1);

            var result = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id);

            Assert.InRange(result.Enrollment!.EnrollmentDate, before, DateTime.UtcNow.AddMinutes(1));
        }

        [Fact]
        public void Enroll_UnknownCourse_ReturnsCourseNotFound()
        {
            using var db = new TestDatabase();

            var result = db.Enrollments.Enroll(db.Ana.Id, 9999, db.Claire.Id);

            Assert.Equal(EnrollmentError.CourseNotFound, result.Error);
            Assert.Empty(db.Enrollments.GetAll());
        }

        [Fact]
        public void Enroll_UnknownTutor_ReturnsTutorNotFound()
        {
            using var db = new TestDatabase();

            var result = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, 9999);

            Assert.Equal(EnrollmentError.TutorNotFound, result.Error);
            Assert.Empty(db.Enrollments.GetAll());
        }

        [Fact]
        public void Enroll_SameCourseAndTutorTwice_ReturnsAlreadyEnrolled()
        {
            using var db = new TestDatabase();
            db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id);

            var second = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id);

            Assert.Equal(EnrollmentError.AlreadyEnrolled, second.Error);
            Assert.Single(db.Enrollments.GetAll());
        }

        [Fact]
        public void Enroll_SameCourseWithAnotherTutor_IsAllowed()
        {
            using var db = new TestDatabase();
            db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id);

            var second = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Julien.Id);

            Assert.True(second.Succeeded);
            Assert.Equal(2, db.Enrollments.GetAll().Count);
        }

        [Fact]
        public void Enroll_AnotherStudentInTheSameCourseAndTutor_IsAllowed()
        {
            using var db = new TestDatabase();
            db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id);

            var second = db.Enrollments.Enroll(db.Ben.Id, db.Business.Id, db.Claire.Id);

            Assert.True(second.Succeeded);
        }

        [Fact]
        public void Enroll_AfterCancelling_CreatesANewEnrollment()
        {
            using var db = new TestDatabase();
            var first = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id);
            db.Enrollments.RespondToEnrollment(db.Ana.Id, first.Enrollment!.Id, accept: false);

            var again = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id);

            Assert.True(again.Succeeded);
            Assert.Equal(2, db.Enrollments.GetAll().Count);
            Assert.Contains(db.Enrollments.GetAll(), e => e.Status == EnrollmentStatus.Cancelled);
        }

        [Fact]
        public void Database_RefusesTwoActiveEnrollmentsEvenIfTheServiceIsBypassed()
        {
            using var db = new TestDatabase();
            db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id);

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
        public void RespondToEnrollment_StudentConfirmsOwnPendingEnrollment()
        {
            using var db = new TestDatabase();
            var enrollment = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id).Enrollment!;
            db.Payments.MarkAsPaid(enrollment.Payment.Id, "Cash");

            var outcome = db.Enrollments.RespondToEnrollment(db.Ana.Id, enrollment.Id, accept: true);

            Assert.Equal(RespondOutcome.Updated, outcome);
            Assert.Equal(EnrollmentStatus.Confirmed, db.Enrollments.GetById(enrollment.Id).Status);
        }

        [Fact]
        public void RespondToEnrollment_StudentCancelsOwnPendingEnrollment()
        {
            using var db = new TestDatabase();
            var enrollment = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id).Enrollment!;

            var outcome = db.Enrollments.RespondToEnrollment(db.Ana.Id, enrollment.Id, accept: false);

            Assert.Equal(RespondOutcome.Updated, outcome);
            Assert.Equal(EnrollmentStatus.Cancelled, db.Enrollments.GetById(enrollment.Id).Status);
        }

        [Fact]
        public void RespondToEnrollment_AnotherStudentsEnrollment_IsNotFoundAndUnchanged()
        {
            using var db = new TestDatabase();
            var enrollment = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id).Enrollment!;

            var outcome = db.Enrollments.RespondToEnrollment(db.Ben.Id, enrollment.Id, accept: false);

            Assert.Equal(RespondOutcome.NotFound, outcome);
            Assert.Equal(EnrollmentStatus.PendingConfirmation, db.Enrollments.GetById(enrollment.Id).Status);
        }

        [Fact]
        public void RespondToEnrollment_UnknownEnrollment_IsNotFound()
        {
            using var db = new TestDatabase();

            Assert.Equal(RespondOutcome.NotFound, db.Enrollments.RespondToEnrollment(db.Ana.Id, 9999, accept: true));
        }

        [Fact]
        public void RespondToEnrollment_AlreadyConfirmed_IsNotPending()
        {
            using var db = new TestDatabase();
            var enrollment = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id).Enrollment!;
            db.Payments.MarkAsPaid(enrollment.Payment.Id, "Cash");
            db.Enrollments.RespondToEnrollment(db.Ana.Id, enrollment.Id, accept: true);

            // A confirmed enrollment cannot be cancelled again by replaying the request.
            var outcome = db.Enrollments.RespondToEnrollment(db.Ana.Id, enrollment.Id, accept: false);

            Assert.Equal(RespondOutcome.NotPending, outcome);
            Assert.Equal(EnrollmentStatus.Confirmed, db.Enrollments.GetById(enrollment.Id).Status);
        }

        [Fact]
        public void RespondToEnrollment_OldPendingTextWithASpace_IsStillPending()
        {
            using var db = new TestDatabase();
            var enrollment = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id).Enrollment!;
            db.Context.Enrollments.Find(enrollment.Id)!.Status = "Pending Confirmation";
            db.Context.SaveChanges();
            db.Payments.MarkAsPaid(enrollment.Payment.Id, "Cash");

            var outcome = db.Enrollments.RespondToEnrollment(db.Ana.Id, enrollment.Id, accept: true);

            Assert.Equal(RespondOutcome.Updated, outcome);
        }

        [Theory]
        [InlineData(EnrollmentStatus.Confirmed)]
        [InlineData(EnrollmentStatus.Active)]
        [InlineData(EnrollmentStatus.Cancelled)]
        [InlineData(EnrollmentStatus.PendingConfirmation)]
        public void UpdateStatus_AcceptsEveryValidStatus(string status)
        {
            using var db = new TestDatabase();
            var enrollment = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id).Enrollment!;

            Assert.True(db.Enrollments.UpdateStatus(enrollment.Id, status));
            Assert.Equal(status, db.Enrollments.GetById(enrollment.Id).Status);
        }

        [Theory]
        [InlineData("Hacked")]
        [InlineData("")]
        [InlineData("confirmed")]
        public void UpdateStatus_RejectsInvalidStatusesAndKeepsTheOldOne(string status)
        {
            using var db = new TestDatabase();
            var enrollment = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id).Enrollment!;

            Assert.False(db.Enrollments.UpdateStatus(enrollment.Id, status));
            Assert.Equal(EnrollmentStatus.PendingConfirmation, db.Enrollments.GetById(enrollment.Id).Status);
        }

        [Fact]
        public void UpdateStatus_UnknownEnrollment_ReturnsFalse()
        {
            using var db = new TestDatabase();

            Assert.False(db.Enrollments.UpdateStatus(9999, EnrollmentStatus.Confirmed));
        }

        [Fact]
        public void GetByStudentId_ReturnsOnlyThatStudentsEnrollments()
        {
            using var db = new TestDatabase();
            db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id);
            db.Enrollments.Enroll(db.Ben.Id, db.Travel.Id, db.Julien.Id);

            var anas = db.Enrollments.GetByStudentId(db.Ana.Id);

            Assert.Single(anas);
            Assert.Equal("Business", anas[0].Course.Title);
        }

        [Fact]
        public void Search_ByStudentAndByTutor_FindsTheRightEnrollments()
        {
            using var db = new TestDatabase();
            db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id);
            db.Enrollments.Enroll(db.Ben.Id, db.Travel.Id, db.Julien.Id);

            Assert.Single(db.Enrollments.SearchByStudent("Ana"));
            Assert.Single(db.Enrollments.SearchByTutor("Julien"));
            Assert.Empty(db.Enrollments.SearchByStudent("Nobody"));
            Assert.Equal(2, db.Enrollments.SearchByStudent("").Count);
        }

        [Fact]
        public void AdminMetrics_CountEverythingAndSumPaymentsAndFees()
        {
            using var db = new TestDatabase();
            db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id);
            db.Enrollments.Enroll(db.Ben.Id, db.Business.Id, db.Julien.Id);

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
