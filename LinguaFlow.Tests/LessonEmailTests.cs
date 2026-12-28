using System.Net;
using Linguaflow.DAL;
using LinguaFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LinguaFlow.Tests
{
    /// <summary>
    /// The start date and the lessons being charged, in the emails and on the pages. The student enrolls on Wednesday
    /// March 4, 2026 with Claire (Monday to Saturday, 10 am to 3 pm), for Mondays at 10:00 am (1.5 hours) and
    /// Wednesdays at 1:30 pm (1 hour). Classes start Monday March 9: four Mondays (6 hours) and three Wednesdays (3 hours)
    /// are charged, so 9 hours at $45 an hour.
    /// </summary>
    public class LessonEmailTests
    {
        private const string StudentEmail = "maria@email.com";
        private const string StudentPassword = "Maria-Pass-123!";

        private static async Task<(WebApp App, HttpClient Student, int EnrollmentId, int PaymentId)> EnrollAsync()
        {
            var app = new WebApp();
            app.Clock.Set(DateTimeOffset.Parse("2026-03-04T12:00:00-06:00"));
            await app.CreateStudentAsync(StudentEmail, StudentPassword);
            var student = app.NewBrowser();
            await student.LogInAsync(StudentEmail, StudentPassword);
            int languageId = 0, tutorId = 0, courseId = 0;
            await app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                var claire = await context.Tutors.SingleAsync(t => t.Email == "tutor@linguaflow.com");
                languageId = claire.LanguageId;
                tutorId = claire.Id;
                courseId = (await context.Courses.OrderBy(c => c.Id).FirstAsync()).Id;
            });

            var response = await student.PostFormAsync("/Enrollment/Enroll", new Dictionary<string, string>
            {
                ["tutorId"] = tutorId.ToString(),
                ["courseId"] = courseId.ToString(),
                ["lessons[0].Day"] = "1", ["lessons[0].StartMinute"] = "600", ["lessons[0].DurationMinutes"] = "90",
                ["lessons[1].Day"] = "3", ["lessons[1].StartMinute"] = "810", ["lessons[1].DurationMinutes"] = "60"
            }, await student.GetTokenAsync($"/Tutor/ByLanguage/{languageId}"));
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

            int enrollmentId = 0, paymentId = 0;
            await app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                enrollmentId = (await context.Enrollments.SingleAsync()).Id;
                paymentId = (await context.Payments.SingleAsync()).Id;
            });

            return (app, student, enrollmentId, paymentId);
        }

        [Fact]
        public async Task PaymentEmail_ShowsTheStartDateFirst_ThenTheLessonsAndWhatIsCharged()
        {
            var (app, _, _, _) = await EnrollAsync();
            using var _app = app;

            var email = Assert.Single(app.SentEmails.All, e => e.To == StudentEmail).HtmlBody;

            Assert.Contains("Your first class is on <strong>Monday, March 9, 2026</strong>", email);
            Assert.Contains("Mondays, 10:00 am to 11:30 am (1.5 hours)", email);
            Assert.Contains("Wednesdays, 1:30 pm to 2:30 pm (1 hour)", email);
            Assert.Contains("Lessons you are paying for (March 2026)", email);
            Assert.Contains("Monday, March 9, 2026", email);
            Assert.Contains("Monday, March 30, 2026", email);
            Assert.Contains("Wednesday, March 11, 2026", email);
            Assert.Contains("Wednesday, March 25, 2026", email);
            Assert.DoesNotContain("April", email);                         // only March is charged now
            Assert.Contains("Lessons: 9 hours at $45.00 an hour", email);
            Assert.Contains("$405.00", email);
            Assert.Contains("$20.25", email);
            Assert.Contains("$28.35", email);
            Assert.Contains("$453.60", email);
            Assert.Contains("Each calendar month is charged separately", email);
            Assert.True(email.IndexOf("Your first class is on", StringComparison.Ordinal) < email.IndexOf("Amount to pay", StringComparison.Ordinal),
                "the start date comes before the amount");
        }

        [Fact]
        public async Task PaymentEmail_ListsEveryChargedClass_OnceEach()
        {
            var (app, _, _, _) = await EnrollAsync();
            using var _app = app;

            var email = Assert.Single(app.SentEmails.All, e => e.To == StudentEmail).HtmlBody;

            // 4 Mondays + 3 Wednesdays = 7 classes, each with its date.
            foreach (var date in new[] { "Monday, March 9, 2026", "Monday, March 16, 2026", "Monday, March 23, 2026", "Monday, March 30, 2026",
                                         "Wednesday, March 11, 2026", "Wednesday, March 18, 2026", "Wednesday, March 25, 2026" })
            {
                Assert.Single(System.Text.RegularExpressions.Regex.Matches(email, System.Text.RegularExpressions.Regex.Escape($"<td>{date}</td>")));
            }
        }

        [Fact]
        public async Task ConfirmationEmail_RepeatsTheStartDateAndTheLessons()
        {
            var (app, _, _, paymentId) = await EnrollAsync();
            using var _app = app;
            var admin = app.NewBrowser();
            await admin.LogInAsync("admin@linguaflow.com", "AdminPassword123!");

            await admin.PostFormAsync("/Admin/MarkPaymentPaid", new Dictionary<string, string>
            {
                ["id"] = paymentId.ToString(),
                ["method"] = "E-transfer"
            }, await admin.GetTokenAsync("/Admin/Payments"));

            var email = Assert.Single(app.SentEmails.All, e => e.To == StudentEmail && e.Subject == "Your enrollment is confirmed").HtmlBody;
            Assert.Contains("Your first class is on <strong>Monday, March 9, 2026</strong>", email);
            Assert.Contains("Mondays, 10:00 am to 11:30 am (1.5 hours)", email);
            Assert.Contains("Wednesdays, 1:30 pm to 2:30 pm (1 hour)", email);
            Assert.Contains("Lessons you are paying for (March 2026)", email);
            Assert.Contains("Wednesday, March 25, 2026", email);
        }

        [Fact]
        public async Task TheTutorEmails_NameTheStartDateAndTheWeeklyLessons()
        {
            var (app, _, _, paymentId) = await EnrollAsync();
            using var _app = app;
            var admin = app.NewBrowser();
            await admin.LogInAsync("admin@linguaflow.com", "AdminPassword123!");
            await admin.PostFormAsync("/Admin/MarkPaymentPaid", new Dictionary<string, string>
            {
                ["id"] = paymentId.ToString(),
                ["method"] = "E-transfer"
            }, await admin.GetTokenAsync("/Admin/Payments"));

            foreach (var email in app.SentEmails.All.Where(e => e.To == "tutor@linguaflow.com"))
            {
                Assert.Contains("Monday, March 9, 2026", email.HtmlBody);
                Assert.Contains("Mondays, 10:00 am to 11:30 am (1.5 hours)", email.HtmlBody);
            }

            Assert.Equal(2, app.SentEmails.All.Count(e => e.To == "tutor@linguaflow.com"));
        }

        [Fact]
        public async Task SuccessPage_MyCoursesAndTheTutorsStudentList_ShowTheStartDateAndLessons()
        {
            var (app, student, enrollmentId, _) = await EnrollAsync();
            using var _app = app;

            var myCourses = await (await student.GetAsync("/StudentPanel/MyCourses")).Content.ReadAsStringAsync();
            Assert.Contains("First class: Mon, Mar 9, 2026", myCourses);
            Assert.Contains("Mondays, 10:00 am to 11:30 am (1.5 hours)", myCourses);

            var tutor = app.NewBrowser();
            await tutor.LogInAsync("tutor@linguaflow.com", "TutorPassword123!");
            var students = await (await tutor.GetAsync("/TutorPanel/MyStudents")).Content.ReadAsStringAsync();
            Assert.Contains("First class: Mon, Mar 9, 2026", students);
            Assert.Contains("Wednesdays, 1:30 pm to 2:30 pm (1 hour)", students);

            var admin = app.NewBrowser();
            await admin.LogInAsync("admin@linguaflow.com", "AdminPassword123!");
            var details = await (await admin.GetAsync($"/Enrollment/Details/{enrollmentId}")).Content.ReadAsStringAsync();
            Assert.Contains("Monday, March 9, 2026", details);
            Assert.Contains("Mondays, 10:00 am to 11:30 am (1.5 hours)", details);
        }

        [Fact]
        public async Task SuccessPage_ShowsTheStartDate_ToTheStudentWhoEnrolled_AndNotToAnotherStudent()
        {
            var (app, student, enrollmentId, _) = await EnrollAsync();
            using var _app = app;
            int tutorId = 0, courseId = 0;
            await app.WithServicesAsync(async services =>
            {
                var enrollment = await services.GetRequiredService<LinguaFlowContext>().Enrollments.SingleAsync();
                tutorId = enrollment.TutorId;
                courseId = enrollment.CourseId;
            });
            var url = $"/Enrollment/Success?tutorId={tutorId}&courseId={courseId}&enrollmentId={enrollmentId}";

            var html = await (await student.GetAsync(url)).Content.ReadAsStringAsync();
            Assert.Contains("Monday, March 9, 2026", html);
            Assert.Contains("Mondays, 10:00 am to 11:30 am (1.5 hours)", html);

            await app.CreateStudentAsync("pedro@email.com", "Pedro-Pass-123!", "Pedro", "Rios");
            var pedro = app.NewBrowser();
            await pedro.LogInAsync("pedro@email.com", "Pedro-Pass-123!");
            Assert.Equal(HttpStatusCode.NotFound, (await pedro.GetAsync(url)).StatusCode);
        }

        [Fact]
        public async Task AnEnrollmentMadeBeforeLessonsExisted_StillGetsItsEmailsWithoutDates()
        {
            // An old enrollment has no lessons and no first class date: the emails must not break or show empty dates.
            using var app = new WebApp();
            await app.CreateStudentAsync(StudentEmail, StudentPassword);
            var enrollmentId = 0;
            await app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                var student = await context.Students.SingleAsync(s => s.Email == StudentEmail);
                var tutor = await context.Tutors.FirstAsync();
                var course = await context.Courses.FirstAsync();
                var fee = new TutorFee { TutorId = tutor.Id, FeeAmount = 60m, Status = "Pending", CreatedAt = DateTime.UtcNow };
                var enrollment = new Enrollment
                {
                    StudentId = student.Id, TutorId = tutor.Id, CourseId = course.Id,
                    Status = EnrollmentStatus.PendingConfirmation,
                    Payments = { new Payment { Amount = 112m, Subtotal = 100m, GstAmount = 5m, RstAmount = 7m, Status = "Pending", Method = "Pending", CreatedAt = DateTime.UtcNow, TutorFee = fee } },
                    TutorFees = { fee }
                };
                context.Enrollments.Add(enrollment);
                await context.SaveChangesAsync();
                enrollmentId = enrollment.Id;
            });

            await app.WithServicesAsync(async services =>
                await services.GetRequiredService<LinguaFlow.BLL.NotificationService>().SendEnrollmentRequestedAsync(enrollmentId));

            var email = Assert.Single(app.SentEmails.All, e => e.To == StudentEmail).HtmlBody;
            Assert.DoesNotContain("Your first class", email);
            Assert.Contains("Course price", email);
            Assert.Contains("$112.00", email);
        }
    }
}
