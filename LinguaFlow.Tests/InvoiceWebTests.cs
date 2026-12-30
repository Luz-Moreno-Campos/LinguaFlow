using System.Net;
using LinguaFlow.BLL;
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

        private sealed record Row(int EnrollmentId, bool Include, string From, string To, string Reason = "");

        private static async Task<int> EnrollmentIdAsync(WebApp app)
        {
            var id = 0;
            await app.WithServicesAsync(async services =>
                id = (await services.GetRequiredService<LinguaFlowContext>().Enrollments.OrderBy(e => e.Id).FirstAsync()).Id);
            return id;
        }

        private static async Task<HttpResponseMessage> PostRowsAsync(HttpClient admin, string action, string month, params Row[] rows)
        {
            var fields = new Dictionary<string, string> { ["Month"] = month };
            for (var i = 0; i < rows.Length; i++)
            {
                fields[$"Rows[{i}].EnrollmentId"] = rows[i].EnrollmentId.ToString();
                if (rows[i].Include) fields[$"Rows[{i}].Include"] = "true";
                fields[$"Rows[{i}].FromMonth"] = rows[i].From;
                fields[$"Rows[{i}].ToMonth"] = rows[i].To;
                fields[$"Rows[{i}].Reason"] = rows[i].Reason;
            }

            return await admin.PostFormAsync("/Admin/" + action, fields, await admin.GetTokenAsync("/Admin/Payments"));
        }

        private static async Task<HttpResponseMessage> CreateInvoicesAsync(WebApp app, HttpClient admin, string month)
            => await PostRowsAsync(admin, "CreateInvoices", month, new Row(await EnrollmentIdAsync(app), true, month, month));

        [Fact]
        public async Task PaymentsPage_OffersThisMonthAndTheNextTwelve_WithTheNextMonthSelected_AndNoInvoiceIsCreatedFromIt()
        {
            var (app, _, admin) = await ConfirmedStudentAsync();
            using var _app = app;

            var html = await (await admin.GetAsync("/Admin/Payments")).Content.ReadAsStringAsync();

            Assert.Contains("<option value=\"2026-12\">December 2026</option>", html);
            Assert.Matches("<option value=\"2027-01\"[^>]*selected[^>]*>January 2027</option>", html);
            Assert.Contains("<option value=\"2027-12\">December 2027</option>", html);
            Assert.DoesNotContain("2028-01", html);
            Assert.DoesNotContain("2026-11", html);
            Assert.Contains("Review invoices", html);
        }

        [Fact]
        public async Task TheReviewList_ShowsEveryStudentTicked_WithTheAmount_AndCreatesNothing()
        {
            var (app, _, admin) = await ConfirmedStudentAsync();
            using var _app = app;

            var html = await (await admin.GetAsync("/Admin/ReviewInvoices?month=2027-01")).Content.ReadAsStringAsync();

            Assert.Contains("Review invoices: January 2027", html);
            Assert.Contains("Test Student", html);
            Assert.Matches("name=\"Rows\\[0\\]\\.Include\" value=\"true\" checked", html);
            Assert.Contains("$", html);
            Assert.Contains("Create and email the invoices", html);
            await app.WithServicesAsync(async services =>
                Assert.Equal(1, await services.GetRequiredService<LinguaFlowContext>().Payments.CountAsync()));
            Assert.DoesNotContain(app.SentEmails.All, e => e.Subject.StartsWith("Invoice for"));
        }

        [Fact]
        public async Task TheReviewList_RefusesAMonthOutsideTheList()
        {
            var (app, _, admin) = await ConfirmedStudentAsync();
            using var _app = app;

            var response = await admin.GetAsync("/Admin/ReviewInvoices?month=2029-01");

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        }

        [Fact]
        public async Task ANotInvoicedStudent_NeedsAReason_AndNothingIsCreatedWithoutIt()
        {
            var (app, _, admin) = await ConfirmedStudentAsync();
            using var _app = app;
            var id = await EnrollmentIdAsync(app);

            var response = await PostRowsAsync(admin, "CreateInvoices", "2027-01", new Row(id, false, "2027-01", "2027-01", "   "));
            var html = await response.Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains("Write the reason Test Student is not invoiced", html);
            Assert.Contains("is-invalid", html);
            await app.WithServicesAsync(async services =>
                Assert.Equal(1, await services.GetRequiredService<LinguaFlowContext>().Payments.CountAsync()));
            Assert.DoesNotContain(app.SentEmails.All, e => e.Subject.StartsWith("Invoice for"));
        }

        [Fact]
        public async Task ANotInvoicedStudent_IsLeftOut_AndTheReasonAppearsInTheMessage()
        {
            var (app, _, admin) = await ConfirmedStudentAsync();
            using var _app = app;
            var id = await EnrollmentIdAsync(app);

            var response = await PostRowsAsync(admin, "CreateInvoices", "2027-01", new Row(id, false, "2027-01", "2027-01", "On holiday in January"));
            var page = await (await admin.GetAsync("/Admin/Payments")).Content.ReadAsStringAsync();

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("Not invoiced by choice: Test Student (On holiday in January)", page);
            Assert.Contains("On holiday in January", page);
            await app.WithServicesAsync(async services =>
                Assert.Equal(1, await services.GetRequiredService<LinguaFlowContext>().Payments.CountAsync()));
            Assert.DoesNotContain(app.SentEmails.All, e => e.Subject.StartsWith("Invoice for"));
        }

        [Fact]
        public async Task TheReasonForNotInvoicing_IsSaved_AndListedOnThePaymentsPageLater()
        {
            var (app, _, admin) = await ConfirmedStudentAsync();
            using var _app = app;
            var id = await EnrollmentIdAsync(app);

            await PostRowsAsync(admin, "CreateInvoices", "2027-01", new Row(id, false, "2027-01", "2027-01", "On holiday in January"));
            await admin.GetAsync("/Admin/Payments"); // shows the confirmation message once
            var later = await (await admin.GetAsync("/Admin/Payments")).Content.ReadAsStringAsync();

            await app.WithServicesAsync(async services =>
            {
                var saved = await services.GetRequiredService<LinguaFlowContext>().InvoiceExclusions.SingleAsync();
                Assert.Equal(id, saved.EnrollmentId);
                Assert.Equal(new DateOnly(2027, 1, 1), saved.Month);
                Assert.Equal("On holiday in January", saved.Reason);
            });
            Assert.DoesNotContain("Not invoiced by choice", later);
            Assert.Contains("<td>On holiday in January</td>", later);
            Assert.Contains("<td>January 2027</td>", later);
        }

        [Fact]
        public async Task TheReviewList_StartsUntickedWithTheSavedReason_ForThatMonthOnly()
        {
            var (app, _, admin) = await ConfirmedStudentAsync();
            using var _app = app;
            var id = await EnrollmentIdAsync(app);
            await PostRowsAsync(admin, "CreateInvoices", "2027-01", new Row(id, false, "2027-01", "2027-01", "On holiday in January"));

            var january = await (await admin.GetAsync("/Admin/ReviewInvoices?month=2027-01")).Content.ReadAsStringAsync();
            var february = await (await admin.GetAsync("/Admin/ReviewInvoices?month=2027-02")).Content.ReadAsStringAsync();

            Assert.DoesNotMatch("name=\"Rows\\[0\\]\\.Include\" value=\"true\" checked", january);
            Assert.Contains("value=\"On holiday in January\"", january);
            Assert.Matches("name=\"Rows\\[0\\]\\.Include\" value=\"true\" checked", february);
            Assert.DoesNotContain("On holiday in January", february);
        }

        [Fact]
        public async Task InvoicingAStudentWhoWasLeftOut_ForgetsTheSavedReason()
        {
            var (app, _, admin) = await ConfirmedStudentAsync();
            using var _app = app;
            var id = await EnrollmentIdAsync(app);
            await PostRowsAsync(admin, "CreateInvoices", "2027-01", new Row(id, false, "2027-01", "2027-01", "On holiday in January"));

            await PostRowsAsync(admin, "CreateInvoices", "2027-01", new Row(id, true, "2027-01", "2027-01"));

            await app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                Assert.Equal(2, await context.Payments.CountAsync());
                Assert.Empty(await context.InvoiceExclusions.ToListAsync());
            });
        }

        [Fact]
        public async Task ACustomPeriod_CreatesOneInvoiceForSeveralMonths_AndTheStudentIsLeftOutOfTheMonthsInBetween()
        {
            var (app, _, admin) = await ConfirmedStudentAsync();
            using var _app = app;
            var id = await EnrollmentIdAsync(app);

            var recalculated = await PostRowsAsync(admin, "RecalculateInvoices", "2027-01", new Row(id, true, "2027-01", "2027-03"));
            var html = await recalculated.Content.ReadAsStringAsync();
            await PostRowsAsync(admin, "CreateInvoices", "2027-01", new Row(id, true, "2027-01", "2027-03"));
            await CreateInvoicesAsync(app, admin, "2027-02");

            Assert.Equal(HttpStatusCode.OK, recalculated.StatusCode);
            Assert.Contains("January to March 2027", html);
            await app.WithServicesAsync(async services =>
            {
                var payments = await services.GetRequiredService<LinguaFlowContext>().Payments.AsNoTracking().OrderBy(p => p.Id).ToListAsync();
                Assert.Equal(2, payments.Count);
                Assert.Equal(new DateOnly(2027, 3, 31), payments[1].PeriodEnd);
            });
            var email = Assert.Single(app.SentEmails.All, e => e.Subject.StartsWith("Invoice for"));
            Assert.StartsWith("Invoice for January to March 2027", email.Subject);
            var review = await (await admin.GetAsync("/Admin/ReviewInvoices?month=2027-02")).Content.ReadAsStringAsync();
            Assert.Contains("Already charged until March 2027.", review);
        }

        [Fact]
        public async Task AMonthOrPeriodOutsideTheList_IsRefused()
        {
            var (app, _, admin) = await ConfirmedStudentAsync();
            using var _app = app;
            var id = await EnrollmentIdAsync(app);

            await PostRowsAsync(admin, "CreateInvoices", "2029-06", new Row(id, true, "2029-06", "2029-06"));
            await PostRowsAsync(admin, "CreateInvoices", "2027-01", new Row(id, true, "2027-01", "2029-06"));
            await PostRowsAsync(admin, "CreateInvoices", "not-a-month", new Row(id, true, "x", "y"));

            await app.WithServicesAsync(async services =>
                Assert.Equal(1, await services.GetRequiredService<LinguaFlowContext>().Payments.CountAsync()));
        }

        [Fact]
        public async Task CreatingTheInvoices_AddsThemToThePage_AndEmailsTheStudentTheMonthsClasses()
        {
            var (app, _, admin) = await ConfirmedStudentAsync();
            using var _app = app;

            var response = await CreateInvoicesAsync(app, admin, "2027-01");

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

            await CreateInvoicesAsync(app, admin, "2027-01");
            await CreateInvoicesAsync(app, admin, "2027-01");

            await app.WithServicesAsync(async services =>
                Assert.Equal(2, await services.GetRequiredService<LinguaFlowContext>().Payments.CountAsync()));
            Assert.Single(app.SentEmails.All, e => e.To == StudentEmail && e.Subject.StartsWith("Invoice for January 2027"));
        }

        private static async Task<AutomaticInvoiceOutcome> RunAutomaticAsync(WebApp app, bool? switchOn = null, int day = 20)
        {
            var outcome = AutomaticInvoiceOutcome.SwitchedOff;
            await app.WithServicesAsync(async services =>
            {
                var automatic = services.GetRequiredService<AutomaticInvoiceService>();
                if (switchOn != null) Assert.True(automatic.SaveSettings(switchOn.Value, day));
                outcome = await automatic.RunIfDueAsync();
            });
            return outcome;
        }

        private static async Task<int> PaymentCountAsync(WebApp app)
        {
            var count = 0;
            await app.WithServicesAsync(async services =>
                count = await services.GetRequiredService<LinguaFlowContext>().Payments.CountAsync());
            return count;
        }

        [Fact]
        public async Task AutomaticInvoices_AreOffUntilTheAdminSwitchesThemOn()
        {
            var (app, _, admin) = await ConfirmedStudentAsync();
            using var _app = app;

            var outcome = await RunAutomaticAsync(app);
            var html = await (await admin.GetAsync("/Admin/Payments")).Content.ReadAsStringAsync();

            Assert.Equal(AutomaticInvoiceOutcome.SwitchedOff, outcome);
            Assert.Equal(1, await PaymentCountAsync(app));
            Assert.Contains("Status: off.", html);
            Assert.Contains("It has not run yet.", html);
            Assert.Matches("id=\"automaticDay\"[^>]*value=\"20\"", html);
        }

        [Fact]
        public async Task AutomaticInvoices_WaitForTheChosenDay_InWinnipegTime()
        {
            var (app, _, _) = await ConfirmedStudentAsync();
            using var _app = app;

            // December 20 at 04:00 UTC is still December 19, 10 pm, in Winnipeg.
            app.Clock.Set(new DateTimeOffset(2026, 12, 20, 4, 0, 0, TimeSpan.Zero));
            var early = await RunAutomaticAsync(app, switchOn: true);
            Assert.Equal(AutomaticInvoiceOutcome.NotDueYet, early);
            Assert.Equal(1, await PaymentCountAsync(app));

            // Three hours later it is December 20, 1 am, in Winnipeg.
            app.Clock.Set(new DateTimeOffset(2026, 12, 20, 7, 0, 0, TimeSpan.Zero));
            var onTheDay = await RunAutomaticAsync(app);
            Assert.Equal(AutomaticInvoiceOutcome.Ran, onTheDay);
            Assert.Equal(2, await PaymentCountAsync(app));
        }

        [Fact]
        public async Task AutomaticInvoices_InvoiceTheNextMonthOnce_AndEmailTheStudent()
        {
            var (app, _, admin) = await ConfirmedStudentAsync();
            using var _app = app;

            var first = await RunAutomaticAsync(app, switchOn: true);
            var second = await RunAutomaticAsync(app);
            app.Clock.Set(new DateTimeOffset(2026, 12, 29, 18, 0, 0, TimeSpan.Zero));
            var third = await RunAutomaticAsync(app);
            var html = await (await admin.GetAsync("/Admin/Payments")).Content.ReadAsStringAsync();

            Assert.Equal(AutomaticInvoiceOutcome.Ran, first);
            Assert.Equal(AutomaticInvoiceOutcome.AlreadyDone, second);
            Assert.Equal(AutomaticInvoiceOutcome.AlreadyDone, third);
            await app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                var invoice = await context.Payments.AsNoTracking().OrderBy(p => p.Id).LastAsync();
                Assert.Equal(new DateOnly(2027, 1, 31), invoice.PeriodEnd);
                Assert.Equal(PaymentStatus.Pending, invoice.Status);
                Assert.Equal(2, await context.Payments.CountAsync());
                var run = await context.AutomaticInvoiceRuns.AsNoTracking().SingleAsync();
                Assert.Equal(new DateOnly(2027, 1, 1), run.Month);
                Assert.Equal((1, 0), (run.Created, run.LeftOut));
            });
            var email = Assert.Single(app.SentEmails.All, e => e.Subject.StartsWith("Invoice for"));
            Assert.StartsWith("Invoice for January 2027", email.Subject);
            Assert.Contains("January 2027 was invoiced on 2026-12-22: 1 created, 0 left out by your reasons, 0 skipped.", html);
        }

        [Fact]
        public async Task AutomaticInvoices_LeaveOutTheStudentsTheAdminSavedAReasonFor()
        {
            var (app, _, admin) = await ConfirmedStudentAsync();
            using var _app = app;
            var id = await EnrollmentIdAsync(app);
            await PostRowsAsync(admin, "CreateInvoices", "2027-01", new Row(id, false, "2027-01", "2027-01", "On holiday in January"));

            var outcome = await RunAutomaticAsync(app, switchOn: true);

            Assert.Equal(AutomaticInvoiceOutcome.Ran, outcome);
            Assert.Equal(1, await PaymentCountAsync(app));
            Assert.DoesNotContain(app.SentEmails.All, e => e.Subject.StartsWith("Invoice for"));
            await app.WithServicesAsync(async services =>
            {
                var run = await services.GetRequiredService<LinguaFlowContext>().AutomaticInvoiceRuns.AsNoTracking().SingleAsync();
                Assert.Equal((0, 1), (run.Created, run.LeftOut));
            });
        }

        [Fact]
        public async Task TheAdmin_SwitchesTheAutomaticInvoicesOnAndOff_AndChoosesTheDay()
        {
            var (app, _, admin) = await ConfirmedStudentAsync();
            using var _app = app;
            var token = await admin.GetTokenAsync("/Admin/Payments");

            await admin.PostFormAsync("/Admin/SetAutomaticInvoices", new Dictionary<string, string> { ["enabled"] = "true", ["day"] = "25" }, token);
            var on = await (await admin.GetAsync("/Admin/Payments")).Content.ReadAsStringAsync();
            await admin.PostFormAsync("/Admin/SetAutomaticInvoices", new Dictionary<string, string> { ["enabled"] = "true", ["day"] = "29" }, token);
            await admin.PostFormAsync("/Admin/SetAutomaticInvoices", new Dictionary<string, string> { ["enabled"] = "true", ["day"] = "0" }, token);

            Assert.Contains("Automatic invoices are on: the next month is invoiced on day 25", on);
            Assert.Contains("Status: on.", on);
            await app.WithServicesAsync(async services =>
            {
                var settings = await services.GetRequiredService<LinguaFlowContext>().InvoiceAutomationSettings.AsNoTracking().SingleAsync();
                Assert.Equal((true, 25), (settings.Enabled, settings.DayOfMonth));
            });

            await admin.PostFormAsync("/Admin/SetAutomaticInvoices", new Dictionary<string, string> { ["day"] = "25", ["enabled"] = "false" }, token);
            await app.WithServicesAsync(async services =>
                Assert.False((await services.GetRequiredService<LinguaFlowContext>().InvoiceAutomationSettings.AsNoTracking().SingleAsync()).Enabled));
        }

        [Fact]
        public async Task OnlyTheAdmin_CanSwitchTheAutomaticInvoices()
        {
            var (app, student, _) = await ConfirmedStudentAsync();
            using var _app = app;

            var response = await student.PostFormAsync("/Admin/SetAutomaticInvoices",
                new Dictionary<string, string> { ["enabled"] = "true", ["day"] = "20" },
                await student.GetTokenAsync("/StudentPanel/MyCourses"));

            Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(AutomaticInvoiceOutcome.SwitchedOff, await RunAutomaticAsync(app));
        }

        [Fact]
        public async Task OnlyTheAdmin_CanCreateInvoices()
        {
            var (app, student, _) = await ConfirmedStudentAsync();
            using var _app = app;

            var response = await student.PostFormAsync("/Admin/CreateInvoices", new Dictionary<string, string>
            {
                ["Month"] = "2027-01",
                ["Rows[0].EnrollmentId"] = "1",
                ["Rows[0].Include"] = "true",
                ["Rows[0].FromMonth"] = "2027-01",
                ["Rows[0].ToMonth"] = "2027-01"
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
            await CreateInvoicesAsync(app, admin, "2027-01");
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
            await CreateInvoicesAsync(app, admin, "2027-01");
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
