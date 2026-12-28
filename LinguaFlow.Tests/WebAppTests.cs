using System.Net;
using System.Text.RegularExpressions;
using Linguaflow.DAL;
using LinguaFlow.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LinguaFlow.Tests
{
    /// <summary>Tests that run the whole application: pages, login, roles, forms and database.</summary>
    public class WebAppTests
    {
        private const string StudentEmail = "maria@email.com";
        private const string StudentPassword = "Maria-Pass-123!";

        private static async Task<(int LanguageId, int TutorId, int CourseId)> FirstFrenchChoiceAsync(WebApp app)
        {
            (int, int, int) result = default;

            await app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                var tutor = await context.Tutors.OrderBy(t => t.Id).FirstAsync();
                var course = await context.Courses.OrderBy(c => c.Id).FirstAsync();
                result = (tutor.LanguageId, tutor.Id, course.Id);
            });

            return result;
        }

        private static Task<List<Enrollment>> EnrollmentsAsync(WebApp app)
        {
            List<Enrollment> list = new();

            return app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                list = await context.Enrollments.Include(e => e.Payment).Include(e => e.TutorFee).ToListAsync();
            }).ContinueWith(_ => list);
        }

        private static async Task<int> StudentIdAsync(WebApp app, string email)
        {
            var id = 0;

            await app.WithServicesAsync(async services =>
            {
                id = (await services.GetRequiredService<LinguaFlowContext>()
                    .Students.SingleAsync(s => s.Email == email)).Id;
            });

            return id;
        }

        [Theory]
        [InlineData("/Identity/Account/Login")]
        [InlineData("/Home/Privacy")]
        public async Task EveryPageExceptHome_HasABackButton(string url)
        {
            using var app = new WebApp();

            var html = await (await app.NewBrowser().GetAsync(url)).Content.ReadAsStringAsync();

            Assert.Contains("data-lf-back", html);
        }

        [Fact]
        public async Task HomePage_HasNoBackButton_AndTheLoggedInPanelsHaveOne()
        {
            using var app = new WebApp();
            var home = await (await app.NewBrowser().GetAsync("/")).Content.ReadAsStringAsync();
            var admin = app.NewBrowser();
            await admin.LogInAsync("admin@linguaflow.com", "AdminPassword123!");

            var payments = await (await admin.GetAsync("/Admin/Payments")).Content.ReadAsStringAsync();

            Assert.DoesNotContain("data-lf-back", home);
            Assert.Contains("data-lf-back", payments);
        }

        [Fact]
        public async Task CoursePage_ShowsTheMinimumTheLessonLengthsTheHourlyPriceTheBillingRuleAndTheExtraHoursNote()
        {
            using var app = new WebApp();
            var (languageId, _, _) = await FirstFrenchChoiceAsync(app);

            var html = await (await app.NewBrowser().GetAsync($"/Tutor/ByLanguage/{languageId}")).Content.ReadAsStringAsync();

            Assert.Contains("1 hour a week", html);
            Assert.Contains("Each lesson lasts 1, 1.5 or 2 hours", html);
            Assert.Contains("Price per hour", html);
            Assert.DoesNotContain("Monthly price", html);
            Assert.Contains("once per calendar month", html);
            Assert.Contains("as many hours a week as you like", html);
            Assert.Contains("data-price=\"45.00\"", html);   // the seeded Business course
        }

        [Fact]
        public async Task HomePage_ListsTheSeededLanguages()
        {
            using var app = new WebApp();
            var browser = app.NewBrowser();

            var response = await browser.GetAsync("/");
            var html = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("French", html);
            Assert.Contains("Italian", html);
        }

        [Fact]
        public async Task RegisterPage_Opens()
        {
            using var app = new WebApp();
            var browser = app.NewBrowser();

            var response = await browser.GetAsync("/Identity/Account/Register");
            var html = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("Input.FirstName", html);
            Assert.Contains("Input.LastName", html);
        }

        [Fact]
        public async Task Register_CreatesAnAccountInTheStudentRoleWithAStudentProfile()
        {
            using var app = new WebApp();
            var browser = app.NewBrowser();
            var token = await browser.GetTokenAsync("/Identity/Account/Register");

            var response = await browser.PostFormAsync("/Identity/Account/Register", new Dictionary<string, string>
            {
                ["Input.FirstName"] = "Maria",
                ["Input.LastName"] = "Garcia",
                ["Input.Email"] = StudentEmail,
                ["Input.Password"] = StudentPassword,
                ["Input.ConfirmPassword"] = StudentPassword
            }, token);

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("RegisterConfirmation", response.Headers.Location!.ToString());

            await app.WithServicesAsync(async services =>
            {
                var users = services.GetRequiredService<UserManager<IdentityUser>>();
                var context = services.GetRequiredService<LinguaFlowContext>();

                var user = await users.FindByEmailAsync(StudentEmail);
                Assert.NotNull(user);
                Assert.True(await users.IsInRoleAsync(user!, "Student"));

                var student = await context.Students.SingleAsync(s => s.Email == StudentEmail);
                Assert.Equal("Maria", student.FirstName);
                Assert.Equal("Garcia", student.LastName);
            });
        }

        [Fact]
        public async Task Register_WithTheEmailOfAStudentCreatedByAnAdmin_LinksToThatProfile()
        {
            using var app = new WebApp();
            await app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                context.Students.Add(new Student { FirstName = "Created", LastName = "ByAdmin", Email = StudentEmail });
                await context.SaveChangesAsync();
            });
            var browser = app.NewBrowser();
            var token = await browser.GetTokenAsync("/Identity/Account/Register");

            await browser.PostFormAsync("/Identity/Account/Register", new Dictionary<string, string>
            {
                ["Input.FirstName"] = "Maria",
                ["Input.LastName"] = "Garcia",
                ["Input.Email"] = StudentEmail,
                ["Input.Password"] = StudentPassword,
                ["Input.ConfirmPassword"] = StudentPassword
            }, token);

            await app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                var student = await context.Students.SingleAsync(s => s.Email == StudentEmail);
                Assert.Equal("Created", student.FirstName);
            });
        }

        [Fact]
        public async Task Register_SameEmailTwice_ShowsAnErrorAndCreatesNothingNew()
        {
            using var app = new WebApp();
            await app.CreateStudentAsync(StudentEmail, StudentPassword);
            var browser = app.NewBrowser();
            var token = await browser.GetTokenAsync("/Identity/Account/Register");

            var response = await browser.PostFormAsync("/Identity/Account/Register", new Dictionary<string, string>
            {
                ["Input.FirstName"] = "Other",
                ["Input.LastName"] = "Person",
                ["Input.Email"] = StudentEmail,
                ["Input.Password"] = StudentPassword,
                ["Input.ConfirmPassword"] = StudentPassword
            }, token);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            await app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                Assert.Equal(1, await context.Students.CountAsync(s => s.Email == StudentEmail));
            });
        }

        [Fact]
        public async Task AnonymousVisitor_IsSentToTheLoginPageForAdminPages()
        {
            using var app = new WebApp();
            var browser = app.NewBrowser();

            var response = await browser.GetAsync("/Student");

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("/Identity/Account/Login", response.Headers.Location!.ToString());
        }

        [Fact]
        public async Task Student_CannotOpenAdminPages()
        {
            using var app = new WebApp();
            await app.CreateStudentAsync(StudentEmail, StudentPassword);
            var browser = app.NewBrowser();
            await browser.LogInAsync(StudentEmail, StudentPassword);

            var response = await browser.GetAsync("/Student");

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("AccessDenied", response.Headers.Location!.ToString());
        }

        [Fact]
        public async Task PostWithoutAnAntiforgeryToken_IsRejected()
        {
            using var app = new WebApp();
            var browser = app.NewBrowser();
            await browser.LogInAsync("admin@linguaflow.com", "AdminPassword123!");

            var response = await browser.PostFormAsync("/Student/Create", new Dictionary<string, string>
            {
                ["FirstName"] = "Evil",
                ["LastName"] = "Request",
                ["Email"] = "evil@email.com"
            });

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            await app.WithServicesAsync(async services =>
            {
                Assert.False(await services.GetRequiredService<LinguaFlowContext>()
                    .Students.AnyAsync(s => s.Email == "evil@email.com"));
            });
        }

        [Fact]
        public async Task Student_CanEnrollAndTheEnrollmentIsPendingWithPaymentAndFee()
        {
            using var app = new WebApp();
            await app.CreateStudentAsync(StudentEmail, StudentPassword);
            var (languageId, tutorId, courseId) = await FirstFrenchChoiceAsync(app);
            var browser = app.NewBrowser();
            await browser.LogInAsync(StudentEmail, StudentPassword);
            var token = await browser.GetTokenAsync($"/Tutor/ByLanguage/{languageId}");

            var response = await browser.PostFormAsync("/Enrollment/Enroll", new Dictionary<string, string>
            {
                ["tutorId"] = tutorId.ToString(),
                ["courseId"] = courseId.ToString()
            }, token);

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("/Enrollment/Success", response.Headers.Location!.ToString());

            var enrollment = Assert.Single(await EnrollmentsAsync(app));
            Assert.Equal(EnrollmentStatus.PendingConfirmation, enrollment.Status);
            Assert.NotNull(enrollment.Payment);
            Assert.NotNull(enrollment.TutorFee);
        }

        [Fact]
        public async Task Student_EnrollingTwice_ShowsAnErrorAndKeepsOneEnrollment()
        {
            using var app = new WebApp();
            await app.CreateStudentAsync(StudentEmail, StudentPassword);
            var (languageId, tutorId, courseId) = await FirstFrenchChoiceAsync(app);
            var browser = app.NewBrowser();
            await browser.LogInAsync(StudentEmail, StudentPassword);
            var form = new Dictionary<string, string>
            {
                ["tutorId"] = tutorId.ToString(),
                ["courseId"] = courseId.ToString()
            };

            await browser.PostFormAsync("/Enrollment/Enroll", form, await browser.GetTokenAsync($"/Tutor/ByLanguage/{languageId}"));
            var second = await browser.PostFormAsync("/Enrollment/Enroll", form, await browser.GetTokenAsync($"/Tutor/ByLanguage/{languageId}"));

            Assert.Equal(HttpStatusCode.Redirect, second.StatusCode);
            Assert.Contains($"/Tutor/ByLanguage/{languageId}", second.Headers.Location!.ToString());
            Assert.Single(await EnrollmentsAsync(app));

            var page = await (await browser.GetAsync($"/Tutor/ByLanguage/{languageId}")).Content.ReadAsStringAsync();
            Assert.Contains("already enrolled", page);
        }

        [Fact]
        public async Task Student_EnrollingWithAnUnknownCourse_GetsNotFoundInsteadOfAServerError()
        {
            using var app = new WebApp();
            await app.CreateStudentAsync(StudentEmail, StudentPassword);
            var (languageId, tutorId, _) = await FirstFrenchChoiceAsync(app);
            var browser = app.NewBrowser();
            await browser.LogInAsync(StudentEmail, StudentPassword);

            var response = await browser.PostFormAsync("/Enrollment/Enroll", new Dictionary<string, string>
            {
                ["tutorId"] = tutorId.ToString(),
                ["courseId"] = "9999"
            }, await browser.GetTokenAsync($"/Tutor/ByLanguage/{languageId}"));

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Empty(await EnrollmentsAsync(app));
        }

        [Fact]
        public async Task Student_CannotConfirmOrCancelAnotherStudentsEnrollment()
        {
            using var app = new WebApp();
            await app.CreateStudentAsync(StudentEmail, StudentPassword);
            await app.CreateStudentAsync("pedro@email.com", "Pedro-Pass-123!", "Pedro", "Rios");
            var (languageId, tutorId, courseId) = await FirstFrenchChoiceAsync(app);

            var maria = app.NewBrowser();
            await maria.LogInAsync(StudentEmail, StudentPassword);
            await maria.PostFormAsync("/Enrollment/Enroll", new Dictionary<string, string>
            {
                ["tutorId"] = tutorId.ToString(),
                ["courseId"] = courseId.ToString()
            }, await maria.GetTokenAsync($"/Tutor/ByLanguage/{languageId}"));
            var mariasEnrollmentId = (await EnrollmentsAsync(app)).Single().Id;

            var pedro = app.NewBrowser();
            await pedro.LogInAsync("pedro@email.com", "Pedro-Pass-123!");
            var response = await pedro.PostFormAsync("/StudentPanel/CancelEnrollment", new Dictionary<string, string>
            {
                ["enrollmentId"] = mariasEnrollmentId.ToString(),
            }, await pedro.GetTokenAsync($"/Tutor/ByLanguage/{languageId}"));

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Equal(EnrollmentStatus.PendingConfirmation, (await EnrollmentsAsync(app)).Single().Status);
        }

        [Fact]
        public async Task MyCourses_AsksForConfirmationBeforeCancelling()
        {
            using var app = new WebApp();
            await app.CreateStudentAsync(StudentEmail, StudentPassword);
            var (languageId, tutorId, courseId) = await FirstFrenchChoiceAsync(app);
            var student = app.NewBrowser();
            await student.LogInAsync(StudentEmail, StudentPassword);
            await student.PostFormAsync("/Enrollment/Enroll", new Dictionary<string, string>
            {
                ["tutorId"] = tutorId.ToString(),
                ["courseId"] = courseId.ToString()
            }, await student.GetTokenAsync($"/Tutor/ByLanguage/{languageId}"));
            var enrollmentId = (await EnrollmentsAsync(app)).Single().Id;

            var html = await (await student.GetAsync("/StudentPanel/MyCourses")).Content.ReadAsStringAsync();

            // The row's Cancel button only opens the confirmation window; it does not submit anything itself.
            Assert.Contains("data-bs-target=\"#cancelModal\"", html);
            Assert.Contains($"data-enrollment-id=\"{enrollmentId}\"", html);
            Assert.Contains("Yes, cancel enrollment", html);
            Assert.Contains("Keep my enrollment", html);
            // The only form that cancels is the one inside the confirmation window, and it carries the antiforgery token.
            Assert.Equal(1, Regex.Matches(html, "action=\"/StudentPanel/CancelEnrollment\"").Count);
            Assert.Contains("__RequestVerificationToken", html);
        }

        [Fact]
        public async Task Admin_CannotDeleteAStudentWhoHasEnrollments_AndSeesAMessage()
        {
            using var app = new WebApp();
            await app.CreateStudentAsync(StudentEmail, StudentPassword);
            var (languageId, tutorId, courseId) = await FirstFrenchChoiceAsync(app);
            var student = app.NewBrowser();
            await student.LogInAsync(StudentEmail, StudentPassword);
            await student.PostFormAsync("/Enrollment/Enroll", new Dictionary<string, string>
            {
                ["tutorId"] = tutorId.ToString(),
                ["courseId"] = courseId.ToString()
            }, await student.GetTokenAsync($"/Tutor/ByLanguage/{languageId}"));
            var studentId = await StudentIdAsync(app, StudentEmail);

            var admin = app.NewBrowser();
            await admin.LogInAsync("admin@linguaflow.com", "AdminPassword123!");
            var response = await admin.PostFormAsync("/Student/DeleteConfirmed", new Dictionary<string, string>
            {
                ["id"] = studentId.ToString()
            }, await admin.GetTokenAsync($"/Student/Delete/{studentId}"));

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            var list = await (await admin.GetAsync("/Student")).Content.ReadAsStringAsync();
            Assert.Contains("cannot be deleted", list);
            Assert.Equal(studentId, await StudentIdAsync(app, StudentEmail));
        }

        [Fact]
        public async Task Admin_CannotSetAnEnrollmentToAMadeUpStatus()
        {
            using var app = new WebApp();
            await app.CreateStudentAsync(StudentEmail, StudentPassword);
            var (languageId, tutorId, courseId) = await FirstFrenchChoiceAsync(app);
            var student = app.NewBrowser();
            await student.LogInAsync(StudentEmail, StudentPassword);
            await student.PostFormAsync("/Enrollment/Enroll", new Dictionary<string, string>
            {
                ["tutorId"] = tutorId.ToString(),
                ["courseId"] = courseId.ToString()
            }, await student.GetTokenAsync($"/Tutor/ByLanguage/{languageId}"));
            var enrollmentId = (await EnrollmentsAsync(app)).Single().Id;

            var admin = app.NewBrowser();
            await admin.LogInAsync("admin@linguaflow.com", "AdminPassword123!");
            await admin.PostFormAsync("/Enrollment/UpdateStatus", new Dictionary<string, string>
            {
                ["id"] = enrollmentId.ToString(),
                ["status"] = "Hacked",
                ["reason"] = "test"
            }, await admin.GetTokenAsync("/Enrollment"));

            Assert.Equal(EnrollmentStatus.PendingConfirmation, (await EnrollmentsAsync(app)).Single().Status);
        }

        [Fact]
        public async Task Admin_StatusOverride_NeedsAReason_AndShowsInTheEnrollmentHistory()
        {
            using var app = new WebApp();
            await app.CreateStudentAsync(StudentEmail, StudentPassword);
            var (languageId, tutorId, courseId) = await FirstFrenchChoiceAsync(app);
            var student = app.NewBrowser();
            await student.LogInAsync(StudentEmail, StudentPassword);
            await student.PostFormAsync("/Enrollment/Enroll", new Dictionary<string, string>
            {
                ["tutorId"] = tutorId.ToString(),
                ["courseId"] = courseId.ToString()
            }, await student.GetTokenAsync($"/Tutor/ByLanguage/{languageId}"));
            var enrollmentId = (await EnrollmentsAsync(app)).Single().Id;
            var admin = app.NewBrowser();
            await admin.LogInAsync("admin@linguaflow.com", "AdminPassword123!");
            var token = await admin.GetTokenAsync("/Enrollment");

            await admin.PostFormAsync("/Enrollment/UpdateStatus", new Dictionary<string, string>
            {
                ["id"] = enrollmentId.ToString(),
                ["status"] = "Confirmed",
                ["reason"] = ""
            }, token);
            Assert.Equal(EnrollmentStatus.PendingConfirmation, (await EnrollmentsAsync(app)).Single().Status);

            await admin.PostFormAsync("/Enrollment/UpdateStatus", new Dictionary<string, string>
            {
                ["id"] = enrollmentId.ToString(),
                ["status"] = "Confirmed",
                ["reason"] = "Paid cash at the school desk"
            }, token);

            Assert.Equal(EnrollmentStatus.Confirmed, (await EnrollmentsAsync(app)).Single().Status);
            var details = await (await admin.GetAsync($"/Enrollment/Details/{enrollmentId}")).Content.ReadAsStringAsync();
            Assert.Contains("Paid cash at the school desk", details);
            Assert.Contains("admin@linguaflow.com", details);
        }

        [Fact]
        public async Task Admin_CanCreateTheFirstTutorBecauseTheLanguageListHasEveryLanguage()
        {
            using var app = new WebApp();
            await app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                context.Tutors.RemoveRange(context.Tutors);
                await context.SaveChangesAsync();
            });
            var admin = app.NewBrowser();
            await admin.LogInAsync("admin@linguaflow.com", "AdminPassword123!");

            var html = await (await admin.GetAsync("/Tutor/Create")).Content.ReadAsStringAsync();

            foreach (var language in new[] { "English", "Spanish", "French", "German", "Italian" })
            {
                Assert.Contains(language, html);
            }
        }

        [Fact]
        public async Task StudentEditPage_HasNoPasswordFieldAndTheEmailIsReadOnly()
        {
            using var app = new WebApp();
            await app.CreateStudentAsync(StudentEmail, StudentPassword);
            var studentId = await StudentIdAsync(app, StudentEmail);
            var admin = app.NewBrowser();
            await admin.LogInAsync("admin@linguaflow.com", "AdminPassword123!");

            var html = await (await admin.GetAsync($"/Student/Edit/{studentId}")).Content.ReadAsStringAsync();

            Assert.DoesNotContain("type=\"password\"", html);
            Assert.DoesNotContain(StudentPassword, html);
            Assert.Contains("readonly", html);
        }

        [Fact]
        public async Task Admin_ChangingTheEmailInTheEditFormDoesNotChangeTheStudentsEmail()
        {
            using var app = new WebApp();
            await app.CreateStudentAsync(StudentEmail, StudentPassword);
            var studentId = await StudentIdAsync(app, StudentEmail);
            var admin = app.NewBrowser();
            await admin.LogInAsync("admin@linguaflow.com", "AdminPassword123!");

            await admin.PostFormAsync("/Student/Edit", new Dictionary<string, string>
            {
                ["Id"] = studentId.ToString(),
                ["FirstName"] = "Renamed",
                ["LastName"] = "Student",
                ["Email"] = "other@email.com"
            }, await admin.GetTokenAsync($"/Student/Edit/{studentId}"));

            await app.WithServicesAsync(async services =>
            {
                var student = await services.GetRequiredService<LinguaFlowContext>().Students.FindAsync(studentId);
                Assert.Equal("Renamed", student!.FirstName);
                Assert.Equal(StudentEmail, student.Email);
            });
        }

        [Fact]
        public async Task InProduction_TheDemoAdminAccountDoesNotExist()
        {
            using var app = new WebApp("Production");
            var browser = app.NewBrowser();
            var token = await browser.GetTokenAsync("/Identity/Account/Login");

            var response = await browser.PostFormAsync("/Identity/Account/Login", new Dictionary<string, string>
            {
                ["Input.Email"] = "admin@linguaflow.com",
                ["Input.Password"] = "AdminPassword123!",
                ["Input.RememberMe"] = "false"
            }, token);

            // A failed login shows the form again; a successful one redirects.
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }
}
