using System.Net;
using Linguaflow.DAL;
using LinguaFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LinguaFlow.Tests
{
    /// <summary>The page where a student picks their weekly lessons. The development seed gives Claire Monday to Saturday, 10 am to 3 pm.</summary>
    public class LessonPickerWebTests
    {
        private const string MariaEmail = "maria@email.com";
        private const string MariaPassword = "Maria-Pass-123!";
        private const string PedroEmail = "pedro@email.com";
        private const string PedroPassword = "Pedro-Pass-123!";

        private static async Task<(int LanguageId, int TutorId, int CourseId)> ClaireAndFirstCourseAsync(WebApp app)
        {
            var result = (0, 0, 0);
            await app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                var claire = await context.Tutors.SingleAsync(t => t.Email == "tutor@linguaflow.com");
                var course = await context.Courses.OrderBy(c => c.Id).FirstAsync();
                result = (claire.LanguageId, claire.Id, course.Id);
            });
            return result;
        }

        private static Dictionary<string, string> Form(int tutorId, int courseId, params (int Day, int Start, int Minutes)[] lessons)
        {
            var form = new Dictionary<string, string> { ["tutorId"] = tutorId.ToString(), ["courseId"] = courseId.ToString() };
            for (var i = 0; i < lessons.Length; i++)
            {
                form[$"lessons[{i}].Day"] = lessons[i].Day.ToString();
                form[$"lessons[{i}].StartMinute"] = lessons[i].Start.ToString();
                form[$"lessons[{i}].DurationMinutes"] = lessons[i].Minutes.ToString();
            }
            return form;
        }

        private static async Task<List<Enrollment>> EnrollmentsAsync(WebApp app)
        {
            var list = new List<Enrollment>();
            await app.WithServicesAsync(async services =>
                list = await services.GetRequiredService<LinguaFlowContext>().Enrollments.Include(e => e.Lessons).ToListAsync());
            return list;
        }

        [Fact]
        public async Task LessonsPage_ShowsTheCourseTheTutorTheHourlyPriceAndTheFreeTimes()
        {
            using var app = new WebApp();
            await app.CreateStudentAsync(MariaEmail, MariaPassword);
            var (_, tutorId, courseId) = await ClaireAndFirstCourseAsync(app);
            var maria = app.NewBrowser();
            await maria.LogInAsync(MariaEmail, MariaPassword);

            var response = await maria.GetAsync($"/Enrollment/Lessons?tutorId={tutorId}&courseId={courseId}");
            var html = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("Choose your lesson times", html);
            Assert.Contains("Claire Dubois", html);
            Assert.Contains("$45.00 per hour", html);                  // the seeded Business course
            Assert.Contains("Monday to Saturday", html);
            Assert.Contains("10:00 am to 3:00 pm", html);
            Assert.Contains("Winnipeg time", html);
            Assert.Contains("1 hour a week", html);                    // the minimum
            Assert.Contains("1.5 hours", html);
            Assert.Contains("\"1\":[[600,900]]", html);                // Monday's free times for the page script
            Assert.Contains("Request enrollment", html);
        }

        [Fact]
        public async Task LessonsPage_IsOnlyForLoggedInStudents()
        {
            using var app = new WebApp();
            var (_, tutorId, courseId) = await ClaireAndFirstCourseAsync(app);

            var anonymous = await app.NewBrowser().GetAsync($"/Enrollment/Lessons?tutorId={tutorId}&courseId={courseId}");
            Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode);
            Assert.Contains("/Identity/Account/Login", anonymous.Headers.Location!.ToString());

            var admin = app.NewBrowser();
            await admin.LogInAsync("admin@linguaflow.com", "AdminPassword123!");
            var asAdmin = await admin.GetAsync($"/Enrollment/Lessons?tutorId={tutorId}&courseId={courseId}");
            Assert.NotEqual(HttpStatusCode.OK, asAdmin.StatusCode);
        }

        [Fact]
        public async Task LessonsPage_WithoutACourse_SendsTheStudentBackToChooseOne()
        {
            using var app = new WebApp();
            await app.CreateStudentAsync(MariaEmail, MariaPassword);
            var (languageId, tutorId, _) = await ClaireAndFirstCourseAsync(app);
            var maria = app.NewBrowser();
            await maria.LogInAsync(MariaEmail, MariaPassword);

            var response = await maria.GetAsync($"/Enrollment/Lessons?tutorId={tutorId}&courseId=0");

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains($"/Tutor/ByLanguage/{languageId}", response.Headers.Location!.ToString());
        }

        [Fact]
        public async Task LessonsPage_UnknownTutorOrCourse_IsNotFound()
        {
            using var app = new WebApp();
            await app.CreateStudentAsync(MariaEmail, MariaPassword);
            var (_, tutorId, courseId) = await ClaireAndFirstCourseAsync(app);
            var maria = app.NewBrowser();
            await maria.LogInAsync(MariaEmail, MariaPassword);

            Assert.Equal(HttpStatusCode.NotFound, (await maria.GetAsync($"/Enrollment/Lessons?tutorId=9999&courseId={courseId}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await maria.GetAsync($"/Enrollment/Lessons?tutorId={tutorId}&courseId=9999")).StatusCode);
        }

        [Fact]
        public async Task Student_EnrollsWithTheirPickedLessons_AndTheyAreSaved()
        {
            using var app = new WebApp();
            await app.CreateStudentAsync(MariaEmail, MariaPassword);
            var (languageId, tutorId, courseId) = await ClaireAndFirstCourseAsync(app);
            var maria = app.NewBrowser();
            await maria.LogInAsync(MariaEmail, MariaPassword);

            var response = await maria.PostFormAsync("/Enrollment/Enroll",
                Form(tutorId, courseId, (1, 600, 90), (3, 690, 60)),    // Mondays 10:00 am for 1.5 hours, Wednesdays 11:30 am for 1 hour
                await maria.GetTokenAsync($"/Tutor/ByLanguage/{languageId}"));

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("/Enrollment/Success", response.Headers.Location!.ToString());
            var lessons = (await EnrollmentsAsync(app)).Single().Lessons.OrderBy(l => l.Day).ToList();
            Assert.Equal(2, lessons.Count);
            Assert.Equal((DayOfWeek.Monday, 600, 90), (lessons[0].Day, lessons[0].StartMinute, lessons[0].DurationMinutes));
            Assert.Equal((DayOfWeek.Wednesday, 690, 60), (lessons[1].Day, lessons[1].StartMinute, lessons[1].DurationMinutes));
        }

        [Fact]
        public async Task Student_WithoutLessons_SeesTheProblemOnThePage_AndNothingIsCreated()
        {
            using var app = new WebApp();
            await app.CreateStudentAsync(MariaEmail, MariaPassword);
            var (languageId, tutorId, courseId) = await ClaireAndFirstCourseAsync(app);
            var maria = app.NewBrowser();
            await maria.LogInAsync(MariaEmail, MariaPassword);

            var response = await maria.PostFormAsync("/Enrollment/Enroll", Form(tutorId, courseId),
                await maria.GetTokenAsync($"/Tutor/ByLanguage/{languageId}"));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("Choose at least one lesson time", await response.Content.ReadAsStringAsync());
            Assert.Empty(await EnrollmentsAsync(app));
        }

        [Fact]
        public async Task Student_WithAHalfFilledRow_IsAskedToCompleteOrClearIt()
        {
            using var app = new WebApp();
            await app.CreateStudentAsync(MariaEmail, MariaPassword);
            var (languageId, tutorId, courseId) = await ClaireAndFirstCourseAsync(app);
            var maria = app.NewBrowser();
            await maria.LogInAsync(MariaEmail, MariaPassword);
            var form = Form(tutorId, courseId);
            form["lessons[0].Day"] = "1";

            var response = await maria.PostFormAsync("/Enrollment/Enroll", form, await maria.GetTokenAsync($"/Tutor/ByLanguage/{languageId}"));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("Fill in the day, the start time and the length", await response.Content.ReadAsStringAsync());
            Assert.Empty(await EnrollmentsAsync(app));
        }

        [Fact]
        public async Task ATimeAlreadyBooked_IsRefusedForTheNextStudent_AndLeftOutOfTheirFreeTimes()
        {
            using var app = new WebApp();
            await app.CreateStudentAsync(MariaEmail, MariaPassword);
            await app.CreateStudentAsync(PedroEmail, PedroPassword, "Pedro", "Rios");
            var (languageId, tutorId, courseId) = await ClaireAndFirstCourseAsync(app);
            var maria = app.NewBrowser();
            await maria.LogInAsync(MariaEmail, MariaPassword);
            await maria.PostFormAsync("/Enrollment/Enroll", Form(tutorId, courseId, (1, 600, 60)),
                await maria.GetTokenAsync($"/Tutor/ByLanguage/{languageId}"));
            var pedro = app.NewBrowser();
            await pedro.LogInAsync(PedroEmail, PedroPassword);

            // Monday 10:00 to 11:00 is Maria's now, so Pedro's free times start at 11:00 am (660).
            var page = await (await pedro.GetAsync($"/Enrollment/Lessons?tutorId={tutorId}&courseId={courseId}")).Content.ReadAsStringAsync();
            Assert.Contains("\"1\":[[660,900]]", page);

            var response = await pedro.PostFormAsync("/Enrollment/Enroll", Form(tutorId, courseId, (1, 600, 60)),
                await pedro.GetTokenAsync($"/Tutor/ByLanguage/{languageId}"));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var html = await response.Content.ReadAsStringAsync();
            Assert.Contains("Monday 10:00 am to 11:00 am is already booked by another student.", html);
            Assert.Single(await EnrollmentsAsync(app));
        }

        [Fact]
        public async Task AfterAProblem_TheLessonsTheStudentPickedStayOnThePage()
        {
            using var app = new WebApp();
            await app.CreateStudentAsync(MariaEmail, MariaPassword);
            var (languageId, tutorId, courseId) = await ClaireAndFirstCourseAsync(app);
            var maria = app.NewBrowser();
            await maria.LogInAsync(MariaEmail, MariaPassword);

            // Monday 9:00 am is before Claire's schedule starts, so it is refused; the choice is shown again.
            var response = await maria.PostFormAsync("/Enrollment/Enroll", Form(tutorId, courseId, (1, 540, 90)),
                await maria.GetTokenAsync($"/Tutor/ByLanguage/{languageId}"));
            var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

            Assert.Contains("outside the tutor's schedule", html);
            Assert.Contains("<option value=\"540\" selected=\"selected\">9:00 am</option>", html);
            Assert.Contains("<option value=\"90\" selected=\"selected\">1.5 hours</option>", html);
        }

        [Fact]
        public async Task TutorCards_LeadToTheLessonPage_ForLoggedInStudents()
        {
            using var app = new WebApp();
            await app.CreateStudentAsync(MariaEmail, MariaPassword);
            var (languageId, tutorId, _) = await ClaireAndFirstCourseAsync(app);
            var maria = app.NewBrowser();
            await maria.LogInAsync(MariaEmail, MariaPassword);

            var html = await (await maria.GetAsync($"/Tutor/ByLanguage/{languageId}")).Content.ReadAsStringAsync();

            Assert.Contains("Choose lesson times", html);
            Assert.Contains("action=\"/Enrollment/Lessons\"", html);
            Assert.Contains($"name=\"tutorId\" value=\"{tutorId}\"", html);
        }
    }
}
