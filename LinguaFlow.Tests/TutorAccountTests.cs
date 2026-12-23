using System.Net;
using Linguaflow.DAL;
using LinguaFlow.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LinguaFlow.Tests
{
    /// <summary>Tests for tutor accounts: linking by email, the tutor panel and what a tutor can and cannot see.</summary>
    public class TutorAccountTests
    {
        // The two tutors the development seed creates. Claire has a login (tutor@linguaflow.com), Julien does not yet.
        private const string ClaireEmail = "tutor@linguaflow.com";
        private const string ClairePassword = "TutorPassword123!";
        private const string JulienEmail = "julien.moreau@linguaflow.com";
        private const string JulienPassword = "Julien-Pass-123!";

        private const string MariaEmail = "maria@email.com";
        private const string MariaPassword = "Maria-Pass-123!";
        private const string PedroEmail = "pedro@email.com";
        private const string PedroPassword = "Pedro-Pass-123!";

        private static async Task<int> TutorIdAsync(WebApp app, string email)
        {
            var id = 0;

            await app.WithServicesAsync(async services =>
            {
                id = (await services.GetRequiredService<LinguaFlowContext>()
                    .Tutors.SingleAsync(t => t.Email == email)).Id;
            });

            return id;
        }

        private static async Task<int> LanguageIdAsync(WebApp app)
        {
            var id = 0;

            await app.WithServicesAsync(async services =>
            {
                id = (await services.GetRequiredService<LinguaFlowContext>().Tutors.FirstAsync()).LanguageId;
            });

            return id;
        }

        private static async Task<List<int>> CourseIdsAsync(WebApp app)
        {
            var ids = new List<int>();

            await app.WithServicesAsync(async services =>
            {
                ids = await services.GetRequiredService<LinguaFlowContext>()
                    .Courses.OrderBy(c => c.Id).Select(c => c.Id).ToListAsync();
            });

            return ids;
        }

        private static async Task EnrollAsync(WebApp app, string email, string password, int tutorId, int courseId)
        {
            var languageId = await LanguageIdAsync(app);
            var browser = app.NewBrowser();
            await browser.LogInAsync(email, password);

            var response = await browser.PostFormAsync("/Enrollment/Enroll", new Dictionary<string, string>
            {
                ["tutorId"] = tutorId.ToString(),
                ["courseId"] = courseId.ToString()
            }, await browser.GetTokenAsync($"/Tutor/ByLanguage/{languageId}"));

            Assert.True(
                response.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.OK,
                $"Enrolling failed with {response.StatusCode}");
        }

        /// <summary>Maria studies with Claire and Pedro studies with Julien.</summary>
        private static async Task<(int ClaireId, int JulienId)> TwoStudentsWithTwoTutorsAsync(WebApp app)
        {
            await app.CreateStudentAsync(MariaEmail, MariaPassword, "Maria", "Garcia");
            await app.CreateStudentAsync(PedroEmail, PedroPassword, "Pedro", "Rios");

            var claireId = await TutorIdAsync(app, ClaireEmail);
            var julienId = await TutorIdAsync(app, JulienEmail);
            var courses = await CourseIdsAsync(app);

            await EnrollAsync(app, MariaEmail, MariaPassword, claireId, courses[0]);
            await EnrollAsync(app, PedroEmail, PedroPassword, julienId, courses[1]);

            return (claireId, julienId);
        }

        [Fact]
        public async Task Register_WithTheEmailOfATutor_GivesTheTutorRoleAndNoStudentProfile()
        {
            using var app = new WebApp();
            var browser = app.NewBrowser();
            var token = await browser.GetTokenAsync("/Identity/Account/Register");

            var response = await browser.PostFormAsync("/Identity/Account/Register", new Dictionary<string, string>
            {
                ["Input.FirstName"] = "Julien",
                ["Input.LastName"] = "Moreau",
                ["Input.Email"] = JulienEmail,
                ["Input.Password"] = JulienPassword,
                ["Input.ConfirmPassword"] = JulienPassword
            }, token);

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

            await app.WithServicesAsync(async services =>
            {
                var users = services.GetRequiredService<UserManager<IdentityUser>>();
                var context = services.GetRequiredService<LinguaFlowContext>();

                var user = await users.FindByEmailAsync(JulienEmail);
                Assert.NotNull(user);
                Assert.True(await users.IsInRoleAsync(user!, "Tutor"));
                Assert.False(await users.IsInRoleAsync(user!, "Student"));
                Assert.False(await context.Students.AnyAsync(s => s.Email == JulienEmail));
            });
        }

        [Fact]
        public async Task Register_WithAnEmailThatIsNotATutor_StillCreatesAStudent()
        {
            using var app = new WebApp();
            var browser = app.NewBrowser();
            var token = await browser.GetTokenAsync("/Identity/Account/Register");

            await browser.PostFormAsync("/Identity/Account/Register", new Dictionary<string, string>
            {
                ["Input.FirstName"] = "Maria",
                ["Input.LastName"] = "Garcia",
                ["Input.Email"] = MariaEmail,
                ["Input.Password"] = MariaPassword,
                ["Input.ConfirmPassword"] = MariaPassword
            }, token);

            await app.WithServicesAsync(async services =>
            {
                var users = services.GetRequiredService<UserManager<IdentityUser>>();
                var user = await users.FindByEmailAsync(MariaEmail);
                Assert.True(await users.IsInRoleAsync(user!, "Student"));
                Assert.False(await users.IsInRoleAsync(user!, "Tutor"));
            });
        }

        [Fact]
        public async Task Anonymous_IsSentToTheLoginPageForTheTutorPanel()
        {
            using var app = new WebApp();
            var browser = app.NewBrowser();

            var response = await browser.GetAsync("/TutorPanel/MyStudents");

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("/Identity/Account/Login", response.Headers.Location!.ToString());
        }

        [Fact]
        public async Task Student_CannotOpenTheTutorPanel()
        {
            using var app = new WebApp();
            await app.CreateStudentAsync(MariaEmail, MariaPassword);
            var browser = app.NewBrowser();
            await browser.LogInAsync(MariaEmail, MariaPassword);

            foreach (var page in new[] { "MyStudents", "MyFees", "MyProfile", "EditProfile" })
            {
                var response = await browser.GetAsync($"/TutorPanel/{page}");

                Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
                Assert.Contains("AccessDenied", response.Headers.Location!.ToString());
            }
        }

        [Fact]
        public async Task Tutor_CannotOpenAdminPages()
        {
            using var app = new WebApp();
            var browser = app.NewBrowser();
            await browser.LogInAsync(ClaireEmail, ClairePassword);

            foreach (var page in new[] { "/Admin/Home", "/Tutor", "/Student", "/Enrollment" })
            {
                var response = await browser.GetAsync(page);

                Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
                Assert.Contains("AccessDenied", response.Headers.Location!.ToString());
            }
        }

        [Fact]
        public async Task Tutor_SeesOnlyTheirOwnStudents()
        {
            using var app = new WebApp();
            await TwoStudentsWithTwoTutorsAsync(app);
            var browser = app.NewBrowser();
            await browser.LogInAsync(ClaireEmail, ClairePassword);

            var response = await browser.GetAsync("/TutorPanel/MyStudents");
            var html = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains(MariaEmail, html);
            Assert.DoesNotContain(PedroEmail, html);
            Assert.DoesNotContain("Rios", html);
        }

        [Fact]
        public async Task Tutor_SeesOnlyTheirOwnFees()
        {
            using var app = new WebApp();
            await TwoStudentsWithTwoTutorsAsync(app);
            var browser = app.NewBrowser();
            await browser.LogInAsync(ClaireEmail, ClairePassword);

            var response = await browser.GetAsync("/TutorPanel/MyFees");
            var html = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("Garcia", html);
            Assert.DoesNotContain("Rios", html);
        }

        [Fact]
        public async Task Tutor_CanEditTheirBioAndAvailability_ButNotTheirNameOrEmail()
        {
            using var app = new WebApp();
            var claireId = await TutorIdAsync(app, ClaireEmail);
            var browser = app.NewBrowser();
            await browser.LogInAsync(ClaireEmail, ClairePassword);

            var response = await browser.PostFormAsync("/TutorPanel/EditProfile", new Dictionary<string, string>
            {
                ["FirstName"] = "Hacked",
                ["LastName"] = "Hacked",
                ["Email"] = "hacked@email.com",
                ["Bio"] = "My new bio",
                ["Availability"] = "Weekends only"
            }, await browser.GetTokenAsync("/TutorPanel/EditProfile"));

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

            await app.WithServicesAsync(async services =>
            {
                var tutor = await services.GetRequiredService<LinguaFlowContext>().Tutors.FindAsync(claireId);
                Assert.Equal("My new bio", tutor!.Bio);
                Assert.Equal("Weekends only", tutor.Availability);
                Assert.Equal("Claire", tutor.FirstName);
                Assert.Equal("Dubois", tutor.LastName);
                Assert.Equal(ClaireEmail, tutor.Email);
            });
        }

        [Fact]
        public async Task Tutor_CannotEditAnotherTutorByPostingTheirId()
        {
            using var app = new WebApp();
            var julienId = await TutorIdAsync(app, JulienEmail);
            var claireId = await TutorIdAsync(app, ClaireEmail);
            var browser = app.NewBrowser();
            await browser.LogInAsync(ClaireEmail, ClairePassword);

            await browser.PostFormAsync("/TutorPanel/EditProfile", new Dictionary<string, string>
            {
                ["Id"] = julienId.ToString(),
                ["Bio"] = "Claire wrote this",
                ["Availability"] = "Claire's hours"
            }, await browser.GetTokenAsync("/TutorPanel/EditProfile"));

            await app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                Assert.Equal("Claire's hours", (await context.Tutors.FindAsync(claireId))!.Availability);
                Assert.NotEqual("Claire's hours", (await context.Tutors.FindAsync(julienId))!.Availability);
            });
        }

        [Fact]
        public async Task Admin_CannotCreateTwoTutorsWithTheSameEmail()
        {
            using var app = new WebApp();
            var languageId = await LanguageIdAsync(app);
            var admin = app.NewBrowser();
            await admin.LogInAsync("admin@linguaflow.com", "AdminPassword123!");

            var response = await admin.PostFormAsync("/Tutor/Create", new Dictionary<string, string>
            {
                ["FirstName"] = "Another",
                ["LastName"] = "Tutor",
                ["Email"] = ClaireEmail,
                ["Bio"] = "A short bio",
                ["LanguageId"] = languageId.ToString(),
                ["Availability"] = "Mondays"
            }, await admin.GetTokenAsync("/Tutor/Create"));

            var html = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("already exists", html);

            await app.WithServicesAsync(async services =>
            {
                var count = await services.GetRequiredService<LinguaFlowContext>()
                    .Tutors.CountAsync(t => t.Email == ClaireEmail);
                Assert.Equal(1, count);
            });
        }

        [Fact]
        public async Task Admin_CannotChangeTheEmailOfATutorWhoAlreadyHasOne()
        {
            using var app = new WebApp();
            var claireId = await TutorIdAsync(app, ClaireEmail);
            var languageId = await LanguageIdAsync(app);
            var admin = app.NewBrowser();
            await admin.LogInAsync("admin@linguaflow.com", "AdminPassword123!");

            await admin.PostFormAsync("/Tutor/Edit", new Dictionary<string, string>
            {
                ["Id"] = claireId.ToString(),
                ["FirstName"] = "Claire",
                ["LastName"] = "Renamed",
                ["Email"] = "other@email.com",
                ["Bio"] = "A short bio",
                ["LanguageId"] = languageId.ToString(),
                ["Availability"] = "Mondays"
            }, await admin.GetTokenAsync($"/Tutor/Edit/{claireId}"));

            await app.WithServicesAsync(async services =>
            {
                var tutor = await services.GetRequiredService<LinguaFlowContext>().Tutors.FindAsync(claireId);
                Assert.Equal("Renamed", tutor!.LastName);
                Assert.Equal(ClaireEmail, tutor.Email);
            });
        }

        [Fact]
        public async Task Admin_CanAddAnEmailToATutorWhoHasNone()
        {
            using var app = new WebApp();
            var languageId = await LanguageIdAsync(app);
            int tutorId = 0;
            await app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                var tutor = new Tutor { FirstName = "Old", LastName = "Tutor", Availability = "Fridays", LanguageId = languageId };
                context.Tutors.Add(tutor);
                await context.SaveChangesAsync();
                tutorId = tutor.Id;
            });
            var admin = app.NewBrowser();
            await admin.LogInAsync("admin@linguaflow.com", "AdminPassword123!");

            await admin.PostFormAsync("/Tutor/Edit", new Dictionary<string, string>
            {
                ["Id"] = tutorId.ToString(),
                ["FirstName"] = "Old",
                ["LastName"] = "Tutor",
                ["Email"] = "old.tutor@email.com",
                ["Bio"] = "A short bio",
                ["LanguageId"] = languageId.ToString(),
                ["Availability"] = "Fridays"
            }, await admin.GetTokenAsync($"/Tutor/Edit/{tutorId}"));

            await app.WithServicesAsync(async services =>
            {
                var tutor = await services.GetRequiredService<LinguaFlowContext>().Tutors.FindAsync(tutorId);
                Assert.Equal("old.tutor@email.com", tutor!.Email);
            });
        }
    }
}
