using System.Net;
using System.Text.RegularExpressions;
using LinguaFlow.BLL;
using LinguaFlowUI.Email;
using Microsoft.Extensions.Logging.Abstractions;

namespace LinguaFlow.Tests
{
    public class EmailTests
    {
        private const string Email = "maria@email.com";
        private const string Password = "Maria-Pass-123!";

        private static Task<HttpResponseMessage> RegisterAsync(WebApp app, HttpClient browser, string token)
        {
            return browser.PostFormAsync("/Identity/Account/Register", new Dictionary<string, string>
            {
                ["Input.FirstName"] = "Maria",
                ["Input.LastName"] = "Garcia",
                ["Input.Email"] = Email,
                ["Input.Password"] = Password,
                ["Input.ConfirmPassword"] = Password
            }, token);
        }

        [Fact]
        public async Task Register_SendsTheConfirmationLinkByEmail_AndTheLinkWorks()
        {
            using var app = new WebApp();
            var browser = app.NewBrowser();
            await RegisterAsync(app, browser, await browser.GetTokenAsync("/Identity/Account/Register"));

            var email = Assert.Single(app.SentEmails.All);
            Assert.Equal(Email, email.To);
            Assert.Equal("Confirm your email", email.Subject);
            var link = Regex.Match(email.HtmlBody, "href='([^']+)'").Groups[1].Value;
            Assert.Contains("ConfirmEmail", link);

            // Before the link is opened the account cannot log in; after, it can.
            var cannot = await browser.PostFormAsync("/Identity/Account/Login", new Dictionary<string, string>
            {
                ["Input.Email"] = Email,
                ["Input.Password"] = Password
            }, await browser.GetTokenAsync("/Identity/Account/Login"));
            Assert.Equal(HttpStatusCode.OK, cannot.StatusCode);

            var confirmed = await browser.GetAsync(WebUtility.HtmlDecode(link));
            Assert.Equal(HttpStatusCode.OK, confirmed.StatusCode);
            await browser.LogInAsync(Email, Password);
        }

        [Fact]
        public async Task RegisterConfirmationPage_NoLongerShowsTheConfirmationLink()
        {
            using var app = new WebApp();
            var browser = app.NewBrowser();
            var response = await RegisterAsync(app, browser, await browser.GetTokenAsync("/Identity/Account/Register"));

            var html = await (await browser.GetAsync(response.Headers.Location)).Content.ReadAsStringAsync();

            Assert.Contains("Check your email", html);
            Assert.DoesNotContain("confirm-link", html);
            Assert.DoesNotContain("ConfirmEmail?", html);
        }

        [Fact]
        public async Task FileDelivery_SavesOneHtmlFile_WithAFileNameThatNeverUsesTheAddress()
        {
            var folder = Path.Combine(Path.GetTempPath(), "linguaflow-email-" + Guid.NewGuid().ToString("N"));
            try
            {
                var delivery = new FileEmailDelivery(folder, NullLogger<FileEmailDelivery>.Instance);

                await delivery.SendAsync("../../evil<b>@x.com", "Hi <script>", "<p>Body</p>");

                var file = Assert.Single(Directory.GetFiles(folder));
                Assert.Equal(folder, Path.GetDirectoryName(file));
                Assert.DoesNotContain("evil", Path.GetFileName(file));
                var content = await File.ReadAllTextAsync(file);
                Assert.Contains("<p>Body</p>", content);
                Assert.DoesNotContain("<script>", content);
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }
    }
}
