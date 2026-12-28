using System.Net;
using Linguaflow.DAL;
using LinguaFlow.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LinguaFlow.Tests
{
    /// <summary>The weekly schedule through the real pages: the admin and tutor forms, and what visitors see.</summary>
    public class TutorScheduleWebTests
    {
        private const string ClaireEmail = "tutor@linguaflow.com";
        private const string ClairePassword = "TutorPassword123!";

        private static async Task<HttpClient> AdminAsync(WebApp app)
        {
            var admin = app.NewBrowser();
            await admin.LogInAsync("admin@linguaflow.com", "AdminPassword123!");
            return admin;
        }

        private static async Task<int> FrenchIdAsync(WebApp app)
        {
            var id = 0;
            await app.WithServicesAsync(async services =>
                id = (await services.GetRequiredService<LinguaFlowContext>().Languages.SingleAsync(l => l.Name == "French")).Id);
            return id;
        }

        private static Dictionary<string, string> NewTutorForm(int languageId, string email) => new()
        {
            ["FirstName"] = "Nora",
            ["LastName"] = "Blanc",
            ["Email"] = email,
            ["Bio"] = "A short bio",
            ["LanguageId"] = languageId.ToString()
        };

        private static void AddBlock(Dictionary<string, string> form, int index, int day, int start, int end)
        {
            form[$"Blocks[{index}].Day"] = day.ToString();
            form[$"Blocks[{index}].StartMinute"] = start.ToString();
            form[$"Blocks[{index}].EndMinute"] = end.ToString();
        }

        private static async Task<List<TutorAvailability>> BlocksOfAsync(WebApp app, string email)
        {
            var blocks = new List<TutorAvailability>();
            await app.WithServicesAsync(async services =>
                blocks = await services.GetRequiredService<LinguaFlowContext>()
                    .TutorAvailabilities.Where(a => a.Tutor.Email == email).OrderBy(a => a.Day).ThenBy(a => a.StartMinute).ToListAsync());
            return blocks;
        }

        [Fact]
        public async Task Admin_CreatesATutorTogetherWithTheWeeklySchedule()
        {
            using var app = new WebApp();
            var admin = await AdminAsync(app);
            var form = NewTutorForm(await FrenchIdAsync(app), "nora.blanc@email.com");
            AddBlock(form, 0, 1, 600, 840);    // Monday 10:00 am to 2:00 pm
            AddBlock(form, 1, 4, 810, 960);    // Thursday 1:30 pm to 4:00 pm

            var response = await admin.PostFormAsync("/Tutor/Create", form, await admin.GetTokenAsync("/Tutor/Create"));

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            var blocks = await BlocksOfAsync(app, "nora.blanc@email.com");
            Assert.Equal(2, blocks.Count);
            Assert.Contains(blocks, b => b.Day == DayOfWeek.Monday && b.StartMinute == 600 && b.EndMinute == 840);
            Assert.Contains(blocks, b => b.Day == DayOfWeek.Thursday && b.StartMinute == 810 && b.EndMinute == 960);
        }

        [Fact]
        public async Task Admin_CanCreateATutorWithNoSchedule_AndRowsLeftEmptyAreIgnored()
        {
            using var app = new WebApp();
            var admin = await AdminAsync(app);
            var form = NewTutorForm(await FrenchIdAsync(app), "empty.schedule@email.com");
            form["Blocks[0].Day"] = "";
            form["Blocks[0].StartMinute"] = "";
            form["Blocks[0].EndMinute"] = "";

            var response = await admin.PostFormAsync("/Tutor/Create", form, await admin.GetTokenAsync("/Tutor/Create"));

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Empty(await BlocksOfAsync(app, "empty.schedule@email.com"));
        }

        [Fact]
        public async Task Admin_CreateWithOverlappingBlocks_ShowsTheProblem_AndCreatesNothing()
        {
            using var app = new WebApp();
            var admin = await AdminAsync(app);
            var form = NewTutorForm(await FrenchIdAsync(app), "overlap@email.com");
            AddBlock(form, 0, 1, 600, 840);
            AddBlock(form, 1, 1, 780, 900);

            var response = await admin.PostFormAsync("/Tutor/Create", form, await admin.GetTokenAsync("/Tutor/Create"));
            var html = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("overlaps", html);
            await app.WithServicesAsync(async services =>
                Assert.False(await services.GetRequiredService<LinguaFlowContext>().Tutors.AnyAsync(t => t.Email == "overlap@email.com")));
        }

        [Fact]
        public async Task Admin_CreateWithAHalfFilledRow_AsksToCompleteOrClearIt()
        {
            using var app = new WebApp();
            var admin = await AdminAsync(app);
            var form = NewTutorForm(await FrenchIdAsync(app), "half@email.com");
            form["Blocks[0].Day"] = "1";
            form["Blocks[0].StartMinute"] = "600";
            form["Blocks[0].EndMinute"] = "";

            var response = await admin.PostFormAsync("/Tutor/Create", form, await admin.GetTokenAsync("/Tutor/Create"));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("Fill in the day, the start and the end", await response.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task Admin_EditReplacesTheSchedule()
        {
            using var app = new WebApp();
            var admin = await AdminAsync(app);
            var languageId = await FrenchIdAsync(app);
            var tutorId = 0;
            await app.WithServicesAsync(async services =>
                tutorId = (await services.GetRequiredService<LinguaFlowContext>().Tutors.SingleAsync(t => t.Email == ClaireEmail)).Id);
            var form = new Dictionary<string, string>
            {
                ["Id"] = tutorId.ToString(),
                ["FirstName"] = "Claire",
                ["LastName"] = "Dubois",
                ["Email"] = ClaireEmail,
                ["Bio"] = "A short bio",
                ["LanguageId"] = languageId.ToString()
            };
            AddBlock(form, 0, 5, 1080, 1260);   // Friday 6:00 pm to 9:00 pm

            var response = await admin.PostFormAsync("/Tutor/Edit", form, await admin.GetTokenAsync($"/Tutor/Edit/{tutorId}"));

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            var blocks = await BlocksOfAsync(app, ClaireEmail);
            Assert.Equal(DayOfWeek.Friday, Assert.Single(blocks).Day);
        }

        [Fact]
        public async Task Tutor_WithAWrongBlock_SeesTheProblem_AndNothingIsSaved()
        {
            using var app = new WebApp();
            var before = await BlocksOfAsync(app, ClaireEmail);
            var browser = app.NewBrowser();
            await browser.LogInAsync(ClaireEmail, ClairePassword);
            var form = new Dictionary<string, string> { ["Bio"] = "A bio that must not be saved" };
            AddBlock(form, 0, 2, 615, 720);     // starts at 10:15

            var response = await browser.PostFormAsync("/TutorPanel/EditProfile", form, await browser.GetTokenAsync("/TutorPanel/EditProfile"));

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("hour or the half hour", await response.Content.ReadAsStringAsync());
            var after = await BlocksOfAsync(app, ClaireEmail);
            Assert.Equal(before.Select(b => (b.Day, b.StartMinute, b.EndMinute)), after.Select(b => (b.Day, b.StartMinute, b.EndMinute)));
            await app.WithServicesAsync(async services =>
                Assert.NotEqual("A bio that must not be saved",
                    (await services.GetRequiredService<LinguaFlowContext>().Tutors.SingleAsync(t => t.Email == ClaireEmail)).Bio));
        }

        [Fact]
        public async Task TutorEditPage_ShowsTheSavedBlocksSelected()
        {
            using var app = new WebApp();
            var browser = app.NewBrowser();
            await browser.LogInAsync(ClaireEmail, ClairePassword);

            var html = await (await browser.GetAsync("/TutorPanel/EditProfile")).Content.ReadAsStringAsync();

            // Claire's seeded schedule starts Monday 10:00 am and ends 3:00 pm.
            Assert.Contains("name=\"Blocks[0].Day\"", html);
            Assert.Contains("<option value=\"1\" selected=\"selected\">Monday</option>", html);
            Assert.Contains("<option value=\"600\" selected=\"selected\">10:00 am</option>", html);
            Assert.Contains("<option value=\"900\" selected=\"selected\">3:00 pm</option>", html);
        }

        [Fact]
        public async Task TutorsPage_ShowsEachTutorsSchedule_ToAnyVisitor()
        {
            using var app = new WebApp();
            var languageId = await FrenchIdAsync(app);

            var html = await (await app.NewBrowser().GetAsync($"/Tutor/ByLanguage/{languageId}")).Content.ReadAsStringAsync();

            Assert.Contains("Monday to Saturday", html);    // Claire
            Assert.Contains("10:00 am to 3:00 pm", html);
            Assert.Contains("Monday and Tuesday", html);    // Julien
            Assert.Contains("1:00 pm to 7:00 pm", html);
            Assert.Contains("Winnipeg time", html);
            Assert.DoesNotContain("No schedule set yet", html);
        }

        [Fact]
        public async Task ATutorWithoutASchedule_ShowsNoScheduleYet()
        {
            using var app = new WebApp();
            var languageId = await FrenchIdAsync(app);
            await app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                context.Tutors.Add(new Tutor { FirstName = "New", LastName = "Tutor", LanguageId = languageId });
                await context.SaveChangesAsync();
            });

            var html = await (await app.NewBrowser().GetAsync($"/Tutor/ByLanguage/{languageId}")).Content.ReadAsStringAsync();

            Assert.Contains("No schedule set yet", html);
        }
    }
}
