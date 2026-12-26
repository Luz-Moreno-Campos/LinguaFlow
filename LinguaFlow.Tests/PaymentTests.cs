using System.Net;
using Linguaflow.DAL;
using LinguaFlow.BLL;
using LinguaFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LinguaFlow.Tests
{
    /// <summary>Tests for marking payments and tutor fees as paid, and for the rule that a student can only confirm after paying.</summary>
    public class PaymentTests
    {
        private const string AdminEmail = "admin@linguaflow.com";
        private const string AdminPassword = "AdminPassword123!";
        private const string StudentEmail = "maria@email.com";
        private const string StudentPassword = "Maria-Pass-123!";

        private static Enrollment NewEnrollment(TestDatabase db)
        {
            return db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id).Enrollment!;
        }

        // ----- service level -----

        [Fact]
        public void MarkAsPaid_RecordsStatusMethodAndDate()
        {
            using var db = new TestDatabase();
            var payment = NewEnrollment(db).Payment;

            var outcome = db.Payments.MarkAsPaid(payment.Id, "E-transfer");

            var saved = db.Context.Payments.AsNoTracking().Single();
            Assert.Equal(MarkPaidOutcome.Updated, outcome);
            Assert.Equal(PaymentStatus.Paid, saved.Status);
            Assert.Equal("E-transfer", saved.Method);
            Assert.NotNull(saved.PaidAt);
        }

        [Fact]
        public void MarkAsPaid_TwiceIsRefusedAndKeepsTheFirstMethod()
        {
            using var db = new TestDatabase();
            var payment = NewEnrollment(db).Payment;
            db.Payments.MarkAsPaid(payment.Id, "Cash");

            var outcome = db.Payments.MarkAsPaid(payment.Id, "Card");

            Assert.Equal(MarkPaidOutcome.AlreadyPaid, outcome);
            Assert.Equal("Cash", db.Context.Payments.AsNoTracking().Single().Method);
        }

        [Fact]
        public void MarkAsPaid_WithAnUnknownMethod_ChangesNothing()
        {
            using var db = new TestDatabase();
            var payment = NewEnrollment(db).Payment;

            var outcome = db.Payments.MarkAsPaid(payment.Id, "Bitcoin");

            Assert.Equal(MarkPaidOutcome.InvalidMethod, outcome);
            Assert.Equal(PaymentStatus.Pending, db.Context.Payments.AsNoTracking().Single().Status);
        }

        [Fact]
        public void MarkAsPaid_UnknownPayment_IsNotFound()
        {
            using var db = new TestDatabase();

            Assert.Equal(MarkPaidOutcome.NotFound, db.Payments.MarkAsPaid(999, "Cash"));
        }

        [Fact]
        public void MarkFeeAsPaid_RecordsStatusAndDate_AndRefusesASecondTime()
        {
            using var db = new TestDatabase();
            var fee = NewEnrollment(db).TutorFee;

            Assert.Equal(MarkPaidOutcome.Updated, db.TutorFees.MarkAsPaid(fee.Id));
            Assert.Equal(MarkPaidOutcome.AlreadyPaid, db.TutorFees.MarkAsPaid(fee.Id));

            var saved = db.Context.TutorFees.AsNoTracking().Single();
            Assert.Equal(PaymentStatus.Paid, saved.Status);
            Assert.NotNull(saved.PaidAt);
            Assert.Equal(MarkPaidOutcome.NotFound, db.TutorFees.MarkAsPaid(999));
        }

        [Fact]
        public void DashboardTotals_FollowThePaymentsAndFeesThatWereMarked()
        {
            using var db = new TestDatabase();
            var first = NewEnrollment(db);
            db.Enrollments.Enroll(db.Ben.Id, db.Travel.Id, db.Claire.Id);

            var before = db.Admin.GetAdminHomeMetrics();
            db.Payments.MarkAsPaid(first.Payment.Id, "Cash");
            db.TutorFees.MarkAsPaid(first.TutorFee.Id);
            var after = db.Admin.GetAdminHomeMetrics();

            Assert.Equal(0m, before.TotalPaymentsReceived);
            Assert.Equal(300.55m, before.TotalPaymentsPending);
            Assert.Equal(200m, after.TotalPaymentsReceived);
            Assert.Equal(100.55m, after.TotalPaymentsPending);
            Assert.Equal(before.TotalFeesPending - 140m, after.TotalFeesPending);
        }

        [Fact]
        public void Student_CannotConfirmBeforeThePaymentIsReceived()
        {
            using var db = new TestDatabase();
            var enrollment = NewEnrollment(db);

            var outcome = db.Enrollments.RespondToEnrollment(db.Ana.Id, enrollment.Id, accept: true);

            Assert.Equal(RespondOutcome.PaymentRequired, outcome);
            Assert.Equal(EnrollmentStatus.PendingConfirmation, db.Enrollments.GetById(enrollment.Id).Status);
        }

        [Fact]
        public void Student_CanConfirmAfterThePaymentIsReceived()
        {
            using var db = new TestDatabase();
            var enrollment = NewEnrollment(db);
            db.Payments.MarkAsPaid(enrollment.Payment.Id, "Card");

            var outcome = db.Enrollments.RespondToEnrollment(db.Ana.Id, enrollment.Id, accept: true);

            Assert.Equal(RespondOutcome.Updated, outcome);
            Assert.Equal(EnrollmentStatus.Confirmed, db.Enrollments.GetById(enrollment.Id).Status);
        }

        [Fact]
        public void Student_CanStillCancelBeforePaying()
        {
            using var db = new TestDatabase();
            var enrollment = NewEnrollment(db);

            var outcome = db.Enrollments.RespondToEnrollment(db.Ana.Id, enrollment.Id, accept: false);

            Assert.Equal(RespondOutcome.Updated, outcome);
            Assert.Equal(EnrollmentStatus.Cancelled, db.Enrollments.GetById(enrollment.Id).Status);
        }

        // ----- whole application -----

        private static async Task<(WebApp App, HttpClient Student, int EnrollmentId, int PaymentId, int FeeId)> EnrolledStudentAsync()
        {
            var app = new WebApp();
            await app.CreateStudentAsync(StudentEmail, StudentPassword);
            var student = app.NewBrowser();
            await student.LogInAsync(StudentEmail, StudentPassword);

            int languageId = 0, enrollmentId = 0, paymentId = 0, feeId = 0, tutorId = 0, courseId = 0;
            await app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                var tutor = await context.Tutors.OrderBy(t => t.Id).FirstAsync();
                languageId = tutor.LanguageId;
                tutorId = tutor.Id;
                courseId = (await context.Courses.OrderBy(c => c.Id).FirstAsync()).Id;
            });

            await student.PostFormAsync("/Enrollment/Enroll", new Dictionary<string, string>
            {
                ["tutorId"] = tutorId.ToString(),
                ["courseId"] = courseId.ToString()
            }, await student.GetTokenAsync($"/Tutor/ByLanguage/{languageId}"));

            await app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                enrollmentId = (await context.Enrollments.SingleAsync()).Id;
                paymentId = (await context.Payments.SingleAsync()).Id;
                feeId = (await context.TutorFees.SingleAsync()).Id;
            });

            return (app, student, enrollmentId, paymentId, feeId);
        }

        [Fact]
        public async Task Admin_SeesThePaymentsPage_AndMarksAPaymentAndAFeeAsPaid()
        {
            var (app, _, _, paymentId, feeId) = await EnrolledStudentAsync();
            using var _app = app;
            var admin = app.NewBrowser();
            await admin.LogInAsync(AdminEmail, AdminPassword);

            var page = await admin.GetAsync("/Admin/Payments");
            Assert.Equal(HttpStatusCode.OK, page.StatusCode);
            Assert.Contains("Mark as received", await page.Content.ReadAsStringAsync());

            var token = await admin.GetTokenAsync("/Admin/Payments");
            await admin.PostFormAsync("/Admin/MarkPaymentPaid", new Dictionary<string, string>
            {
                ["id"] = paymentId.ToString(),
                ["method"] = "Cash"
            }, token);
            await admin.PostFormAsync("/Admin/MarkFeePaid", new Dictionary<string, string>
            {
                ["id"] = feeId.ToString()
            }, token);

            await app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                Assert.Equal(PaymentStatus.Paid, (await context.Payments.SingleAsync()).Status);
                Assert.Equal(PaymentStatus.Paid, (await context.TutorFees.SingleAsync()).Status);
            });
        }

        [Fact]
        public async Task Student_CannotOpenThePaymentsPageOrMarkAnythingAsPaid()
        {
            var (app, student, _, paymentId, feeId) = await EnrolledStudentAsync();
            using var _app = app;

            var page = await student.GetAsync("/Admin/Payments");
            var token = await student.GetTokenAsync("/StudentPanel/MyCourses");
            var payment = await student.PostFormAsync("/Admin/MarkPaymentPaid", new Dictionary<string, string>
            {
                ["id"] = paymentId.ToString(),
                ["method"] = "Cash"
            }, token);
            var fee = await student.PostFormAsync("/Admin/MarkFeePaid", new Dictionary<string, string>
            {
                ["id"] = feeId.ToString()
            }, token);

            Assert.Contains("AccessDenied", page.RequestMessage!.RequestUri!.ToString() + page.Headers.Location);
            Assert.Contains("AccessDenied", payment.Headers.Location?.ToString());
            Assert.Contains("AccessDenied", fee.Headers.Location?.ToString());
            await app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                Assert.Equal(PaymentStatus.Pending, (await context.Payments.SingleAsync()).Status);
                Assert.Equal(PaymentStatus.Pending, (await context.TutorFees.SingleAsync()).Status);
            });
        }

        [Fact]
        public async Task Student_PostingConfirmBeforeTheAdminMarksPayment_StaysPending()
        {
            var (app, student, enrollmentId, _, _) = await EnrolledStudentAsync();
            using var _app = app;

            await student.PostFormAsync("/StudentPanel/ConfirmEnrollment", new Dictionary<string, string>
            {
                ["enrollmentId"] = enrollmentId.ToString(),
                ["accept"] = "true"
            }, await student.GetTokenAsync("/StudentPanel/MyCourses"));

            await app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                Assert.Equal(EnrollmentStatus.PendingConfirmation, (await context.Enrollments.SingleAsync()).Status);
            });
        }
    }
}
