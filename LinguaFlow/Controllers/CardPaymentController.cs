using LinguaFlow.BLL;
using LinguaFlow.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LinguaFlowUI.Controllers
{
    public class CardPaymentController : Controller
    {
        private readonly EnrollmentService _enrollmentService;
        private readonly StudentService _studentService;
        private readonly PaymentService _paymentService;
        private readonly NotificationService _notifications;
        private readonly IPaymentGateway _gateway;
        private readonly ILogger<CardPaymentController> _logger;

        public CardPaymentController(
            EnrollmentService enrollmentService,
            StudentService studentService,
            PaymentService paymentService,
            NotificationService notifications,
            IPaymentGateway gateway,
            ILogger<CardPaymentController> logger)
        {
            _enrollmentService = enrollmentService;
            _studentService = studentService;
            _paymentService = paymentService;
            _notifications = notifications;
            _gateway = gateway;
            _logger = logger;
        }

        /// <summary>The student chose to pay by card: send them to the provider's payment page.</summary>
        [Authorize(Roles = "Student")]
        [HttpPost]
        public async Task<IActionResult> Pay(int paymentId)
        {
            var student = _studentService.GetByEmail(User.Identity?.Name ?? string.Empty);
            var enrollment = _enrollmentService.GetByPaymentId(paymentId);

            // Another student's payment looks the same as one that does not exist.
            if (student == null || enrollment == null || enrollment.StudentId != student.Id)
                return NotFound();

            var payment = enrollment.Payments.Single(p => p.Id == paymentId);

            if (!_gateway.IsConfigured
                || enrollment.Status == EnrollmentStatus.Cancelled
                || payment.Status != PaymentStatus.Pending)
            {
                TempData["ErrorMessage"] = "This payment cannot be made by card.";
                return RedirectToAction("MyCourses", "StudentPanel");
            }

            var back = Url.Action("MyCourses", "StudentPanel", null, Request.Scheme)!;
            var period = payment.PeriodEnd?.ToString(" - MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;

            var url = await _gateway.CreateCheckoutAsync(new CardCheckout(
                payment.Id,
                $"{enrollment.Course.Title}{period} (includes GST and retail sales tax)",
                PaymentService.ToCents(payment.Amount),
                PaymentService.CardCurrency,
                student.Email,
                back + "?card=done",
                back));

            return Redirect(url);
        }

        /// <summary>
        /// Stripe calls this address when a card payment succeeds. There is no login and no form token here:
        /// the signature is what proves the call is genuine.
        /// </summary>
        [AllowAnonymous]
        [IgnoreAntiforgeryToken]
        [HttpPost("/stripe/webhook")]
        public async Task<IActionResult> Webhook()
        {
            using var reader = new StreamReader(Request.Body);
            var payload = await reader.ReadToEndAsync();

            CardPaymentConfirmed? confirmed;

            try
            {
                confirmed = _gateway.ReadWebhook(payload, Request.Headers["Stripe-Signature"].ToString());
            }
            catch (InvalidWebhookException)
            {
                return BadRequest();
            }

            if (confirmed == null)
                return Ok();

            switch (_paymentService.RecordCardPayment(confirmed.PaymentId, confirmed.AmountInCents, confirmed.Currency))
            {
                case MarkPaidOutcome.Updated:
                    await _notifications.SendPaymentReceivedAsync(confirmed.PaymentId);
                    break;

                case MarkPaidOutcome.AmountMismatch:
                case MarkPaidOutcome.NotFound:
                    // Stripe must not keep retrying something we will never accept; the log shows it for the admin.
                    _logger.LogWarning("Card payment {PaymentId} was not accepted (amount {Amount} {Currency}).",
                        confirmed.PaymentId, confirmed.AmountInCents, confirmed.Currency);
                    break;
            }

            return Ok();
        }
    }
}
