using System.Net;
using System.Security.Cryptography;
using System.Text;
using Linguaflow.DAL;
using LinguaFlow.BLL;
using LinguaFlow.Models;
using LinguaFlowUI.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace LinguaFlow.Tests
{
    public class CardPaymentTests
    {
        private const string StudentEmail = "maria@email.com";
        private const string StudentPassword = "Maria-Pass-123!";

        // ----- the real Stripe adapter, with signatures made the way Stripe makes them -----

        private const string Secret = "whsec_test_secret";

        private static StripePaymentGateway RealGateway() =>
            new(new StripeSettings { SecretKey = "sk_test_x", WebhookSecret = Secret });

        private static string Sign(string payload, string secret = Secret)
        {
            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
            var hash = Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes($"{timestamp}.{payload}"))).ToLowerInvariant();

            return $"t={timestamp},v1={hash}";
        }

        private static string Event(string type, string paymentStatus) => """
            {"id":"evt_1","object":"event","api_version":"2020-01-01","type":"TYPE",
             "data":{"object":{"id":"cs_1","object":"checkout.session","payment_status":"STATUS",
             "amount_total":22400,"currency":"cad","metadata":{"paymentId":"7"}}}}
            """.Replace("TYPE", type).Replace("STATUS", paymentStatus);

        [Fact]
        public void Stripe_PaidCheckoutWithAValidSignature_IsReadAsAConfirmedPayment()
        {
            var payload = Event("checkout.session.completed", "paid");

            var result = RealGateway().ReadWebhook(payload, Sign(payload));

            Assert.Equal(new CardPaymentConfirmed(7, 22400, "cad"), result);
        }

        [Fact]
        public void Stripe_WrongSignature_IsRefused()
        {
            var payload = Event("checkout.session.completed", "paid");

            Assert.Throws<InvalidWebhookException>(() => RealGateway().ReadWebhook(payload, Sign(payload, "another-secret")));
            Assert.Throws<InvalidWebhookException>(() => RealGateway().ReadWebhook(payload, ""));
        }

        [Fact]
        public void Stripe_ChangedPayload_IsRefused()
        {
            var payload = Event("checkout.session.completed", "paid");
            var signature = Sign(payload);

            Assert.Throws<InvalidWebhookException>(() =>
                RealGateway().ReadWebhook(payload.Replace("22400", "100"), signature));
        }

        [Theory]
        [InlineData("checkout.session.completed", "unpaid")]
        [InlineData("charge.refunded", "paid")]
        public void Stripe_UnpaidOrOtherEvents_AreIgnored(string type, string status)
        {
            var payload = Event(type, status);

            Assert.Null(RealGateway().ReadWebhook(payload, Sign(payload)));
        }

        [Fact]
        public void Stripe_WithoutKeys_IsNotConfigured()
        {
            Assert.False(new StripePaymentGateway(new StripeSettings()).IsConfigured);
            Assert.True(RealGateway().IsConfigured);
        }

        // ----- the service rule -----

        [Fact]
        public void RecordCardPayment_WrongAmountOrCurrency_ChangesNothing()
        {
            using var db = new TestDatabase();
            var enrollment = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id).Enrollment!;

            Assert.Equal(MarkPaidOutcome.AmountMismatch, db.Payments.RecordCardPayment(enrollment.Payment.Id, 20000, "cad"));
            Assert.Equal(MarkPaidOutcome.AmountMismatch, db.Payments.RecordCardPayment(enrollment.Payment.Id, 22400, "usd"));
            Assert.Equal(PaymentStatus.Pending, db.Context.Payments.AsNoTracking().Single().Status);
        }

        [Fact]
        public void RecordCardPayment_RightAmount_MarksItPaidByCardAndConfirms_AndARepeatDoesNothing()
        {
            using var db = new TestDatabase();
            var enrollment = db.Enrollments.Enroll(db.Ana.Id, db.Business.Id, db.Claire.Id).Enrollment!;

            Assert.Equal(MarkPaidOutcome.Updated, db.Payments.RecordCardPayment(enrollment.Payment.Id, 22400, "CAD"));
            Assert.Equal(MarkPaidOutcome.AlreadyPaid, db.Payments.RecordCardPayment(enrollment.Payment.Id, 22400, "cad"));

            Assert.Equal("Debit/credit card", db.Context.Payments.AsNoTracking().Single().Method);
            Assert.Equal(EnrollmentStatus.Confirmed, db.Enrollments.GetById(enrollment.Id).Status);
        }

        // ----- the pages and the webhook address -----

        private static async Task<(WebApp App, HttpClient Student, int EnrollmentId, int PaymentId)> EnrolledAsync()
        {
            var app = new WebApp();
            await app.CreateStudentAsync(StudentEmail, StudentPassword);
            var student = app.NewBrowser();
            await student.LogInAsync(StudentEmail, StudentPassword);

            int languageId = 0, tutorId = 0, courseId = 0, enrollmentId = 0, paymentId = 0;
            await app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                var tutor = await context.Tutors.OrderBy(t => t.Id).FirstAsync();
                languageId = tutor.LanguageId;
                tutorId = tutor.Id;
                courseId = (await context.Courses.OrderBy(c => c.Id).FirstAsync()).Id;
            });
            await student.PostFormAsync("/Enrollment/Enroll", new Dictionary<string, string>
            {
                ["tutorId"] = tutorId.ToString(),
                ["courseId"] = courseId.ToString()
            }, await student.GetTokenAsync($"/Tutor/ByLanguage/{languageId}"));
            await app.WithServicesAsync(async services =>
            {
                var context = services.GetRequiredService<LinguaFlowContext>();
                enrollmentId = (await context.Enrollments.SingleAsync()).Id;
                paymentId = (await context.Payments.SingleAsync()).Id;
            });

            return (app, student, enrollmentId, paymentId);
        }

        private static async Task<HttpResponseMessage> PostWebhookAsync(WebApp app, string payload, string signature)
        {
            var client = app.NewBrowser();   // no login and no form token
            var request = new HttpRequestMessage(HttpMethod.Post, "/stripe/webhook")
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
            request.Headers.Add("Stripe-Signature", signature);

            return await client.SendAsync(request);
        }

        private static async Task<Payment> PaymentAsync(WebApp app)
        {
            Payment payment = null!;
            await app.WithServicesAsync(async services =>
            {
                payment = await services.GetRequiredService<LinguaFlowContext>().Payments.Include(p => p.Enrollment).SingleAsync();
            });
            return payment;
        }

        [Fact]
        public async Task PayByCard_SendsTheStudentToTheProvider_WithTheTotalInCents()
        {
            var (app, student, enrollmentId, paymentId) = await EnrolledAsync();
            using var _app = app;

            var response = await student.PostFormAsync("/CardPayment/Pay", new Dictionary<string, string>
            {
                ["enrollmentId"] = enrollmentId.ToString()
            }, await student.GetTokenAsync("/StudentPanel/MyCourses"));

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Equal("https://checkout.fake/pay", response.Headers.Location!.ToString());
            var checkout = Assert.Single(app.Gateway.Checkouts);
            Assert.Equal(paymentId, checkout.PaymentId);
            // The seeded course price plus 5% GST and 7% retail sales tax, in cents.
            var payment = await PaymentAsync(app);
            Assert.Equal(payment.Subtotal + payment.GstAmount + payment.RstAmount, payment.Amount);
            Assert.Equal((long)(payment.Amount * 100), checkout.AmountInCents);
            Assert.Equal((long)(payment.Subtotal * 112), checkout.AmountInCents);
            Assert.Equal("cad", checkout.Currency);
            Assert.Equal(StudentEmail, checkout.CustomerEmail);
        }

        [Fact]
        public async Task PayByCard_IsNotAvailableForAnotherStudentsEnrollment_OrWithoutStripeKeys()
        {
            var (app, student, enrollmentId, _) = await EnrolledAsync();
            using var _app = app;
            await app.CreateStudentAsync("pedro@email.com", "Pedro-Pass-123!", "Pedro", "Rios");
            var pedro = app.NewBrowser();
            await pedro.LogInAsync("pedro@email.com", "Pedro-Pass-123!");

            var other = await pedro.PostFormAsync("/CardPayment/Pay", new Dictionary<string, string>
            {
                ["enrollmentId"] = enrollmentId.ToString()
            }, await pedro.GetTokenAsync("/StudentPanel/MyCourses"));

            app.Gateway.IsConfigured = false;
            var html = await (await student.GetAsync("/StudentPanel/MyCourses")).Content.ReadAsStringAsync();
            var notConfigured = await student.PostFormAsync("/CardPayment/Pay", new Dictionary<string, string>
            {
                ["enrollmentId"] = enrollmentId.ToString()
            }, await student.GetTokenAsync("/StudentPanel/MyCourses"));

            Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
            Assert.DoesNotContain("Pay by card", html);
            Assert.Equal(HttpStatusCode.Redirect, notConfigured.StatusCode);
            Assert.Empty(app.Gateway.Checkouts);
        }

        [Fact]
        public async Task MyCourses_ShowsThePayByCardButtonWhenStripeIsSetUp()
        {
            var (app, student, _, _) = await EnrolledAsync();
            using var _app = app;

            var html = await (await student.GetAsync("/StudentPanel/MyCourses")).Content.ReadAsStringAsync();

            Assert.Contains("Pay by card", html);
        }

        [Fact]
        public async Task Webhook_GenuinePaidCard_MarksPaidConfirmsAndEmails_OnceEvenIfSentTwice()
        {
            var (app, _, _, paymentId) = await EnrolledAsync();
            using var _app = app;

            var cents = (long)((await PaymentAsync(app)).Amount * 100);
            var first = await PostWebhookAsync(app, $"{paymentId}:{cents}:cad", "valid");
            var second = await PostWebhookAsync(app, $"{paymentId}:{cents}:cad", "valid");

            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
            Assert.Equal(HttpStatusCode.OK, second.StatusCode);
            var payment = await PaymentAsync(app);
            Assert.Equal(PaymentStatus.Paid, payment.Status);
            Assert.Equal("Debit/credit card", payment.Method);
            Assert.Equal(EnrollmentStatus.Confirmed, payment.Enrollment.Status);
            Assert.Single(app.SentEmails.All, e => e.Subject == "Your enrollment is confirmed");
        }

        [Fact]
        public async Task Webhook_BadSignature_IsRefusedAndNothingChanges()
        {
            var (app, _, _, paymentId) = await EnrolledAsync();
            using var _app = app;

            var response = await PostWebhookAsync(app, $"{paymentId}:22400:cad", "forged");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(PaymentStatus.Pending, (await PaymentAsync(app)).Status);
        }

        [Fact]
        public async Task Webhook_WrongAmount_IsAnsweredButNeverMarksThePaymentPaid()
        {
            var (app, _, _, paymentId) = await EnrolledAsync();
            using var _app = app;

            var response = await PostWebhookAsync(app, $"{paymentId}:100:cad", "valid");

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(PaymentStatus.Pending, (await PaymentAsync(app)).Status);
            Assert.DoesNotContain(app.SentEmails.All, e => e.Subject == "Your enrollment is confirmed");
        }
    }
}
