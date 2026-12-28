using System.Net;
using Linguaflow.DAL;
using LinguaFlow.Models;
using LinguaFlow.BLL;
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
            return db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id, db.Lessons(db.Claire.Id)).Enrollment!;
        }

        // ----- service level -----

        [Fact]
        public void MarkAsPaid_RecordsStatusMethodAndDate()
        {
            using var db = new TestDatabase();
            var payment = NewEnrollment(db).FirstPayment!;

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
            var payment = NewEnrollment(db).FirstPayment!;
            db.Payments.MarkAsPaid(payment.Id, "E-transfer");

            var outcome = db.Payments.MarkAsPaid(payment.Id, "Debit/credit card");

            Assert.Equal(MarkPaidOutcome.AlreadyPaid, outcome);
            Assert.Equal("E-transfer", db.Context.Payments.AsNoTracking().Single().Method);
        }

        [Fact]
        public void MarkAsPaid_WithAnUnknownMethod_ChangesNothing()
        {
            using var db = new TestDatabase();
            var payment = NewEnrollment(db).FirstPayment!;

            var outcome = db.Payments.MarkAsPaid(payment.Id, "Bitcoin");

            Assert.Equal(MarkPaidOutcome.InvalidMethod, outcome);
            Assert.Equal(PaymentStatus.Pending, db.Context.Payments.AsNoTracking().Single().Status);
        }

        [Fact]
        public void MarkAsPaid_UnknownPayment_IsNotFound()
        {
            using var db = new TestDatabase();

            Assert.Equal(MarkPaidOutcome.NotFound, db.Payments.MarkAsPaid(999, "E-transfer"));
        }

        [Fact]
        public void MarkFeeAsPaid_RecordsStatusAndDate_AndRefusesASecondTime()
        {
            using var db = new TestDatabase();
            var fee = NewEnrollment(db).TutorFees.Single();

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
            db.Enrollments.Enroll(db.Ben.Id, db.Travel.Id, db.Claire.Id, db.Lessons(db.Claire.Id));

            var before = db.Admin.GetAdminHomeMetrics();
            db.Payments.MarkAsPaid(first.FirstPayment!.Id, "E-transfer");
            db.TutorFees.MarkAsPaid(first.TutorFees.Single().Id);
            var after = db.Admin.GetAdminHomeMetrics();

            Assert.Equal(0m, before.TotalPaymentsReceived);
            Assert.Equal(336.62m, before.TotalPaymentsPending);
            Assert.Equal(224m, after.TotalPaymentsReceived);
            Assert.Equal(112.62m, after.TotalPaymentsPending);
            Assert.Equal(before.TotalFeesPending - 120m, after.TotalFeesPending);
        }

        [Fact]
        public void MarkAsPaid_ConfirmsAnEnrollmentThatWasWaitingForPayment()
        {
            using var db = new TestDatabase();
            var enrollment = NewEnrollment(db);
            Assert.Equal(EnrollmentStatus.PendingConfirmation, db.Enrollments.GetById(enrollment.Id).Status);

            db.Payments.MarkAsPaid(enrollment.FirstPayment!.Id, "Debit/credit card");

            Assert.Equal(EnrollmentStatus.Confirmed, db.Enrollments.GetById(enrollment.Id).Status);
        }

        [Fact]
        public void MarkAsPaid_DoesNotBringACancelledEnrollmentBack()
        {
            using var db = new TestDatabase();
            var enrollment = NewEnrollment(db);
            db.Enrollments.CancelByStudent(db.Ana.Id, enrollment.Id);

            db.Payments.MarkAsPaid(enrollment.FirstPayment!.Id, "E-transfer");

            Assert.Equal(EnrollmentStatus.Cancelled, db.Enrollments.GetById(enrollment.Id).Status);
        }

        [Fact]
        public void PaymentMethods_AreETransferAndDebitCreditCardOnly()
        {
            Assert.Equal(new[] { "E-transfer", "Debit/credit card" }, PaymentMethods.All);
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

            await student.PostFormAsync("/Enrollment/Enroll", await app.EnrollFormAsync(tutorId, courseId), await student.GetTokenAsync($"/Tutor/ByLanguage/{languageId}"));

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
                ["method"] = "E-transfer"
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
                ["method"] = "E-transfer"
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
        public async Task Enrolling_EmailsThePaymentDetailsToTheStudent_AndTellsTheTutor()
        {
            var (app, _, enrollmentId, _, _) = await EnrolledStudentAsync();
            using var _app = app;

            var toStudent = Assert.Single(app.SentEmails.All, e => e.To == StudentEmail);
            Assert.Contains(NotificationService.ReferenceFor(enrollmentId), toStudent.Subject);
            // 1 course price + GST + retail sales tax + total, the bank details, the reply instruction and the next steps.
            Assert.Contains("GST (5%)", toStudent.HtmlBody);
            Assert.Contains("Retail sales tax (7%)", toStudent.HtmlBody);
            Assert.Contains("Total", toStudent.HtmlBody);
            Assert.Contains("Account number", toStudent.HtmlBody);
            Assert.Contains("Reply to this email with your payment receipt", toStudent.HtmlBody);
            Assert.Contains("email confirming your enrollment", toStudent.HtmlBody);
            Assert.Contains("email with the link to connect to your lesson", toStudent.HtmlBody);
            Assert.Contains(app.SentEmails.All, e => e.To == "tutor@linguaflow.com" && e.Subject.StartsWith("New enrollment request"));
        }

        [Fact]
        public async Task Admin_MarkingThePaymentConfirmsTheEnrollment_AndEmailsStudentAndTutor()
        {
            var (app, _, _, paymentId, _) = await EnrolledStudentAsync();
            using var _app = app;
            var admin = app.NewBrowser();
            await admin.LogInAsync(AdminEmail, AdminPassword);

            await admin.PostFormAsync("/Admin/MarkPaymentPaid", new Dictionary<string, string>
            {
                ["id"] = paymentId.ToString(),
                ["method"] = "E-transfer"
            }, await admin.GetTokenAsync("/Admin/Payments"));

            await app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                Assert.Equal(EnrollmentStatus.Confirmed, (await context.Enrollments.SingleAsync()).Status);
            });
            var confirmed = Assert.Single(app.SentEmails.All, e => e.To == StudentEmail && e.Subject == "Your enrollment is confirmed");
            Assert.Contains("email with the link to connect to your lesson", confirmed.HtmlBody);
            Assert.Contains(app.SentEmails.All, e => e.To == "tutor@linguaflow.com" && e.Subject.StartsWith("Enrollment confirmed"));
        }

        [Fact]
        public async Task Student_CanNoLongerConfirmAnEnrollment()
        {
            var (app, student, enrollmentId, _, _) = await EnrolledStudentAsync();
            using var _app = app;

            var response = await student.PostFormAsync("/StudentPanel/ConfirmEnrollment", new Dictionary<string, string>
            {
                ["enrollmentId"] = enrollmentId.ToString(),
                ["accept"] = "true"
            }, await student.GetTokenAsync("/StudentPanel/MyCourses"));

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            await app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                Assert.Equal(EnrollmentStatus.PendingConfirmation, (await context.Enrollments.SingleAsync()).Status);
            });
        }

        [Fact]
        public async Task Student_CanCancelTheirPendingEnrollment()
        {
            var (app, student, enrollmentId, _, _) = await EnrolledStudentAsync();
            using var _app = app;

            await student.PostFormAsync("/StudentPanel/CancelEnrollment", new Dictionary<string, string>
            {
                ["enrollmentId"] = enrollmentId.ToString()
            }, await student.GetTokenAsync("/StudentPanel/MyCourses"));

            await app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                Assert.Equal(EnrollmentStatus.Cancelled, (await context.Enrollments.SingleAsync()).Status);
            });
        }
    }
}
