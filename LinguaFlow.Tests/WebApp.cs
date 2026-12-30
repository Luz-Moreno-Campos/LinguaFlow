using System.Net;
using System.Text.RegularExpressions;
using Linguaflow.DAL;
using LinguaFlow.BLL;
using LinguaFlowUI;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace LinguaFlow.Tests
{
    /// <summary>The real application running in memory, with SQLite instead of SQL Server.</summary>
    public sealed class WebApp : WebApplicationFactory<Program>
    {
        private readonly SqliteConnection _connection = new("Data Source=:memory:");
        private readonly string _environment;

        public FakePaymentGateway Gateway { get; } = new();

        /// <summary>The clock of the application: Tuesday December 22, 2026 unless a test changes it.</summary>
        public FixedTimeProvider Clock { get; } = FixedTimeProvider.Default();

        /// <summary>Every email the application tried to send.</summary>
        public CapturingEmailDelivery SentEmails { get; } = new();

        public WebApp(string environment = "Development")
        {
            _environment = environment;
            _connection.Open();
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(_environment);

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<LinguaFlowContext>>();
                services.AddDbContext<LinguaFlowContext>(options => options.UseSqlite(_connection));

                // Emails are kept in memory so tests can read them instead of writing files.
                services.RemoveAll<IEmailDelivery>();
                services.AddSingleton(SentEmails);
                services.AddSingleton<IEmailDelivery>(SentEmails);

                // The hourly check is not started: tests call the automatic invoices themselves, at the time they choose.
                foreach (var worker in services.Where(d => d.ImplementationType == typeof(LinguaFlowUI.AutomaticInvoiceWorker)).ToList())
                {
                    services.Remove(worker);
                }

                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(Clock);

                // The card provider is replaced too, so tests never call Stripe.
                services.RemoveAll<IPaymentGateway>();
                services.AddSingleton(Gateway);
                services.AddSingleton<IPaymentGateway>(Gateway);
            });
        }

        public HttpClient NewBrowser()
        {
            return CreateClient(new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                HandleCookies = true
            });
        }

        /// <summary>Runs code with the application's services (database, user manager...).</summary>
        public async Task WithServicesAsync(Func<IServiceProvider, Task> action)
        {
            using var scope = Services.CreateScope();
            await action(scope.ServiceProvider);
        }

        /// <summary>The fields the enroll form sends: the tutor, the course and one 1-hour lesson at the tutor's first free time.</summary>
        public async Task<Dictionary<string, string>> EnrollFormAsync(int tutorId, int courseId)
        {
            var fields = new Dictionary<string, string>
            {
                ["tutorId"] = tutorId.ToString(),
                ["courseId"] = courseId.ToString()
            };

            await WithServicesAsync(services =>
            {
                var free = services.GetRequiredService<LessonBookingService>().GetFreeIntervals(tutorId).First();
                fields["lessons[0].Day"] = ((int)free.Day).ToString();
                fields["lessons[0].StartMinute"] = free.StartMinute.ToString();
                fields["lessons[0].DurationMinutes"] = "60";
                return Task.CompletedTask;
            });

            return fields;
        }

        /// <summary>Creates a confirmed student account and student profile.</summary>
        public async Task CreateStudentAsync(string email, string password, string firstName = "Test", string lastName = "Student")
        {
            await WithServicesAsync(async services =>
            {
                var users = services.GetRequiredService<UserManager<IdentityUser>>();
                var context = services.GetRequiredService<LinguaFlowContext>();

                var user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
                Assert.True((await users.CreateAsync(user, password)).Succeeded);
                Assert.True((await users.AddToRoleAsync(user, "Student")).Succeeded);

                context.Students.Add(new LinguaFlow.Models.Student { FirstName = firstName, LastName = lastName, Email = email });
                await context.SaveChangesAsync();
            });
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);

            if (disposing)
            {
                _connection.Dispose();
            }
        }
    }

    public static class BrowserExtensions
    {
        private static readonly Regex TokenPattern =
            new("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"", RegexOptions.Compiled);

        /// <summary>Opens a page and returns the antiforgery token of its form.</summary>
        public static async Task<string> GetTokenAsync(this HttpClient browser, string url)
        {
            var response = await browser.GetAsync(url);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var match = TokenPattern.Match(await response.Content.ReadAsStringAsync());
            Assert.True(match.Success, $"No antiforgery token found on {url}");

            return WebUtility.HtmlDecode(match.Groups[1].Value);
        }

        public static async Task<HttpResponseMessage> PostFormAsync(
            this HttpClient browser, string url, Dictionary<string, string> fields, string? token = null)
        {
            var body = new Dictionary<string, string>(fields);

            if (token != null)
            {
                body["__RequestVerificationToken"] = token;
            }

            return await browser.PostAsync(url, new FormUrlEncodedContent(body));
        }

        public static async Task LogInAsync(this HttpClient browser, string email, string password)
        {
            var token = await browser.GetTokenAsync("/Identity/Account/Login");

            var response = await browser.PostFormAsync("/Identity/Account/Login", new Dictionary<string, string>
            {
                ["Input.Email"] = email,
                ["Input.Password"] = password,
                ["Input.RememberMe"] = "false"
            }, token);

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        }
    }
}
