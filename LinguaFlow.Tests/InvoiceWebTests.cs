using System.Net;
using LinguaFlow.Models;
using Linguaflow.DAL;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LinguaFlow.Tests
{
    /// <summary>The "Create invoices" button, the invoice email and what the student sees. The clock shows December 22, 2026.</summary>
    public class InvoiceWebTests
    {
        private const string AdminEmail = "admin@linguaflow.com";
        private const string AdminPassword = "AdminPassword123!";
        private const string StudentEmail = "maria@email.com";
        private const string StudentPassword = "Maria-Pass-123!";

        /// <summary>A student who enrolled and whose first payment the admin recorded.</summary>
        private static async Task<(WebApp App, HttpClient Student, HttpClient Admin)> ConfirmedStudentAsync()
        {
            var app = new WebApp();
            await app.CreateStudentAsync(StudentEmail, StudentPassword);
            var student = app.NewBrowser();
            await student.LogInAsync(StudentEmail, StudentPassword);

            int languageId = 0, tutorId = 0, courseId = 0, paymentId = 0;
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
                paymentId = (await services.GetRequiredService<LinguaFlowContext>().Payments.SingleAsync()).Id);

            var admin = app.NewBrowser();
            await admin.LogInAsync(AdminEmail, AdminPassword);
            await admin.PostFormAsync("/Admin/MarkPaymentPaid", new Dictionary<string, string>
            {
                ["id"] = paymentId.ToString(),
                ["method"] = "E-transfer"
            }, await admin.GetTokenAsync("/Admin/Payments"));

            return (app, student, admin);
        }

        private static Task<HttpResponseMessage> CreateInvoicesAsync(HttpClient admin, string month)
            => admin.GetTokenAsync("/Admin/Payments").ContinueWith(t => admin.PostFormAsync("/Admin/CreateInvoices", new Dictionary<string, string>
            {
                ["month"] = month
            }, t.Result)).Unwrap();

        [Fact]
        public async Task PaymentsPage_OffersThisMonthAndTheNextTwo_WithTheNextMonthSelected_AndAskForConfirmation()
        {
            var (app, _, admin) = await ConfirmedStudentAsync();
            using var _app = app;

            var html = await (await admin.GetAsync("/Admin/Payments")).Content.ReadAsStringAsync();

            Assert.Contains("<option value=\"2026-12\">December 2026</option>", html);
            Assert.Matches("<option value=\"2027-01\"[^>]*selected[^>]*>January 2027</option>", html);
            Assert.Contains("<option value=\"2027-02\">February 2027</option>", html);
            Assert.DoesNotContain("2027-03", html);
            Assert.Contains("id=\"invoiceModal\"", html);
        }

        [Fact]
        public async Task CreatingTheInvoices_AddsThemToThePage_AndEmailsTheStudentTheMonthsClasses()
        {
            var (app, _, admin) = await ConfirmedStudentAsync();
            using var _app = app;

            var response = await CreateInvoicesAsync(admin, "2027-01");

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            await app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                var invoice = await context.Payments.Include(p => p.TutorFee).SingleAsync(p => p.PeriodEnd == new DateOnly(2027, 1, 31));
                Assert.Equal(PaymentStatus.Pending, invoice.Status);
                Assert.NotNull(invoice.TutorFee);
            });
            var email = Assert.Single(app.SentEmails.All, e => e.To == StudentEmail && e.Subject.StartsWith("Invoice for January 2027"));
            Assert.Contains("January 2027", email.HtmlBody);
            Assert.Contains("Lessons you are paying for (January 2027)", email.HtmlBody);
            Assert.Contains("Total", email.HtmlBody);
            Assert.Contains("Account number", email.HtmlBody);
            Assert.Contains("-202701", email.Subject);

            var page = await (await admin.GetAsync("/Admin/Payments")).Content.ReadAsStringAsync();
            Assert.Contains("January 2027", page);
        }

        [Fact]
        public async Task CreatingTheSameInvoicesTwice_ChargesOnce_AndSendsOneEmail()
        {
            var (app, _, admin) = await ConfirmedStudentAsync();
            using var _app = app;

            await CreateInvoicesAsync(admin, "2027-01");
            await CreateInvoicesAsync(admin, "2027-01");

            await app.WithServicesAsync(async services =>
                Assert.Equal(2, await services.GetRequiredService<LinguaFlowContext>().Payments.CountAsync()));
            Assert.Single(app.SentEmails.All, e => e.To == StudentEmail && e.Subject.StartsWith("Invoice for January 2027"));
        }

        [Fact]
        public async Task AMonthOutsideTheList_IsRefused()
        {
            var (app, _, admin) = await ConfirmedStudentAsync();
            using var _app = app;

            await CreateInvoicesAsync(admin, "2027-06");
            await CreateInvoicesAsync(admin, "not-a-month");

            await app.WithServicesAsync(async services =>
                Assert.Equal(1, await services.GetRequiredService<LinguaFlowContext>().Payments.CountAsync()));
        }

        [Fact]
        public async Task OnlyTheAdmin_CanCreateInvoices()
        {
            var (app, student, _) = await ConfirmedStudentAsync();
            using var _app = app;

            var response = await student.PostFormAsync("/Admin/CreateInvoices", new Dictionary<string, string>
            {
                ["month"] = "2027-01"
            }, await student.GetTokenAsync("/StudentPanel/MyCourses"));

            Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
            await app.WithServicesAsync(async services =>
                Assert.Equal(1, await services.GetRequiredService<LinguaFlowContext>().Payments.CountAsync()));
        }

        [Fact]
        public async Task TheStudent_SeesEveryPayment_AndCanPayTheInvoiceByCard_ButNotAnotherStudentsInvoice()
        {
            var (app, student, admin) = await ConfirmedStudentAsync();
            using var _app = app;
            app.Gateway.IsConfigured = true;
            await CreateInvoicesAsync(admin, "2027-01");
            int invoiceId = 0;
            await app.WithServicesAsync(async services =>
                invoiceId = (await services.GetRequiredService<LinguaFlowContext>().Payments.SingleAsync(p => p.PeriodEnd == new DateOnly(2027, 1, 31))).Id);

            var html = await (await student.GetAsync("/StudentPanel/MyCourses")).Content.ReadAsStringAsync();
            var pay = await student.PostFormAsync("/CardPayment/Pay", new Dictionary<string, string>
            {
                ["paymentId"] = invoiceId.ToString()
            }, await student.GetTokenAsync("/StudentPanel/MyCourses"));

            Assert.Contains("December 2026", html);
            Assert.Contains("January 2027", html);
            Assert.Contains("Received", html);
            Assert.Single(System.Text.RegularExpressions.Regex.Matches(html, "Pay by card"));
            Assert.Equal(HttpStatusCode.Redirect, pay.StatusCode);
            var checkout = Assert.Single(app.Gateway.Checkouts);
            Assert.Equal(invoiceId, checkout.PaymentId);
            Assert.Contains("January 2027", checkout.Description);

            await app.CreateStudentAsync("pedro@email.com", "Pedro-Pass-123!", "Pedro", "Rios");
            var pedro = app.NewBrowser();
            await pedro.LogInAsync("pedro@email.com", "Pedro-Pass-123!");
            var other = await pedro.PostFormAsync("/CardPayment/Pay", new Dictionary<string, string>
            {
                ["paymentId"] = invoiceId.ToString()
            }, await pedro.GetTokenAsync("/StudentPanel/MyCourses"));
            Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
        }

        [Fact]
        public async Task RecordingAnInvoicePayment_SendsAReceipt_NotAnotherEnrollmentConfirmation()
        {
            var (app, _, admin) = await ConfirmedStudentAsync();
            using var _app = app;
            await CreateInvoicesAsync(admin, "2027-01");
            int invoiceId = 0;
            await app.WithServicesAsync(async services =>
                invoiceId = (await services.GetRequiredService<LinguaFlowContext>().Payments.SingleAsync(p => p.PeriodEnd == new DateOnly(2027, 1, 31))).Id);

            await admin.PostFormAsync("/Admin/MarkPaymentPaid", new Dictionary<string, string>
            {
                ["id"] = invoiceId.ToString(),
                ["method"] = "E-transfer"
            }, await admin.GetTokenAsync("/Admin/Payments"));

            Assert.Single(app.SentEmails.All, e => e.To == StudentEmail && e.Subject == "Your enrollment is confirmed");
            var receipt = Assert.Single(app.SentEmails.All, e => e.To == StudentEmail && e.Subject == "Payment received for January 2027");
            Assert.Contains("We received your payment", receipt.HtmlBody);
        }
    }
}
