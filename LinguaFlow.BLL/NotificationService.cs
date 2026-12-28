using System.Globalization;
using System.Net;
using System.Text;
using Linguaflow.DAL;
using LinguaFlow.Models;
using Microsoft.Extensions.Logging;

namespace LinguaFlow.BLL
{
    /// <summary>Writes and sends the emails about an enrollment. A failed email never breaks the action that caused it.</summary>
    public class NotificationService
    {
        private readonly IEmailDelivery _delivery;
        private readonly EnrollmentRepository _enrollments;
        private readonly PaymentInstructions _instructions;
        private readonly ILogger<NotificationService> _logger;
        private readonly IPaymentGateway _gateway;

        public NotificationService(
            IPaymentGateway gateway,
            IEmailDelivery delivery,
            EnrollmentRepository enrollments,
            PaymentInstructions instructions,
            ILogger<NotificationService> logger)
        {
            _gateway = gateway;
            _delivery = delivery;
            _enrollments = enrollments;
            _instructions = instructions;
            _logger = logger;
        }

        /// <summary>
        /// The code the student writes on the e-transfer so the admin can match it to an enrollment. The first payment
        /// uses it as it is; each monthly invoice adds its month ("LF-00012-202603").
        /// </summary>
        public static string ReferenceFor(int enrollmentId)
        {
            return "LF-" + enrollmentId.ToString("D5", CultureInfo.InvariantCulture);
        }

        public static string ReferenceFor(Enrollment e, Payment payment)
        {
            if (e.FirstPayment?.Id == payment.Id || payment.PeriodEnd == null)
            {
                return ReferenceFor(e.Id);
            }

            return ReferenceFor(e.Id) + "-" + payment.PeriodEnd.Value.ToString("yyyyMM", CultureInfo.InvariantCulture);
        }

        /// <summary>After enrolling: the payment details go to the student and a heads-up goes to the tutor.</summary>
        public async Task SendEnrollmentRequestedAsync(int enrollmentId)
        {
            var e = _enrollments.GetById(enrollmentId);
            if (e == null || e.FirstPayment == null) return;

            var payment = e.FirstPayment;
            var reference = ReferenceFor(e, payment);

            var student = new StringBuilder();
            student.Append($"<p>Hi {H(e.Student.FirstName)},</p>");
            student.Append($"<p>Thank you for enrolling in <strong>{H(e.Course.Title)}</strong> with {H(e.Tutor.FirstName)} {H(e.Tutor.LastName)}. ");
            student.Append("To complete your enrollment, please make your payment.</p>");
            student.Append(LessonsBlock(e, payment, showStart: true));
            student.Append(AmountToPay(payment));
            student.Append(HowToPay(reference, confirmsEnrollment: true));

            student.Append("<h3>What happens next (e-transfer or bank transfer)</h3>");
            student.Append("<ol>");
            student.Append("<li>Make the payment.</li>");
            student.Append("<li><strong>Reply to this email with your payment receipt</strong> (a screenshot or PDF is fine).</li>");
            student.Append("<li>We check the payment and confirm your enrollment. You will receive an email confirming your enrollment.</li>");
            student.Append("<li>You will receive an email with the link to connect to your lesson.</li>");
            student.Append("</ol>");
            student.Append($"<p>{H(_instructions.SchoolName)}</p>");

            await SafeSendAsync(e.Student.Email, $"Payment details for your enrollment ({reference})", student.ToString());

            if (!string.IsNullOrWhiteSpace(e.Tutor.Email))
            {
                var tutor =
                    $"<p>Hi {H(e.Tutor.FirstName)},</p>" +
                    $"<p>{H(e.Student.FirstName)} {H(e.Student.LastName)} requested <strong>{H(e.Course.Title)}</strong> with you. " +
                    "The enrollment is waiting for the student's payment. " +
                    "You will get another email when it is confirmed, and then you should contact the student within 24 hours to schedule the first lesson.</p>" +
                    LessonsBlock(e, payment, showStart: true, includeCharged: false);

                await SafeSendAsync(e.Tutor.Email, $"New enrollment request: {e.Course.Title}", tutor);
            }
        }

        /// <summary>A monthly invoice: the student gets the month's classes, the amount and how to pay.</summary>
        public async Task SendInvoiceAsync(int paymentId)
        {
            var e = _enrollments.GetByPaymentId(paymentId);
            var payment = e?.Payments.FirstOrDefault(p => p.Id == paymentId);
            if (e == null || payment == null) return;

            var reference = ReferenceFor(e, payment);
            var month = MonthName(payment);

            var student = new StringBuilder();
            student.Append($"<p>Hi {H(e.Student.FirstName)},</p>");
            student.Append($"<p>Here is your invoice for <strong>{H(month)}</strong> for <strong>{H(e.Course.Title)}</strong> with {H(e.Tutor.FirstName)} {H(e.Tutor.LastName)}.</p>");
            student.Append(LessonsBlock(e, payment, showStart: false));
            student.Append(AmountToPay(payment));
            student.Append(HowToPay(reference, confirmsEnrollment: false));
            student.Append("<h3>What happens next (e-transfer or bank transfer)</h3>");
            student.Append("<ol>");
            student.Append("<li>Make the payment.</li>");
            student.Append("<li><strong>Reply to this email with your payment receipt</strong> (a screenshot or PDF is fine).</li>");
            student.Append("<li>We check the payment and email you to confirm that we received it.</li>");
            student.Append("</ol>");
            student.Append($"<p>{H(_instructions.SchoolName)}</p>");

            await SafeSendAsync(e.Student.Email, $"Invoice for {month}: {e.Course.Title} ({reference})", student.ToString());
        }

        /// <summary>After the admin records a payment: the student is told it was received. The first payment also confirms the enrollment.</summary>
        public async Task SendPaymentReceivedAsync(int paymentId)
        {
            var e = _enrollments.GetByPaymentId(paymentId);
            var payment = e?.Payments.FirstOrDefault(p => p.Id == paymentId);
            if (e == null || payment == null) return;

            var reference = ReferenceFor(e, payment);

            if (e.FirstPayment!.Id != payment.Id)
            {
                var month = MonthName(payment);
                var receipt =
                    $"<p>Hi {H(e.Student.FirstName)},</p>" +
                    $"<p>We received your payment of <strong>{Money(payment.Amount)}</strong> ({H(reference)}) " +
                    $"for <strong>{H(e.Course.Title)}</strong> in {H(month)}. Thank you.</p>" +
                    LessonsBlock(e, payment, showStart: false) +
                    $"<p>{H(_instructions.SchoolName)}</p>";

                await SafeSendAsync(e.Student.Email, $"Payment received for {month}", receipt);
                return;
            }

            var student =
                $"<p>Hi {H(e.Student.FirstName)},</p>" +
                $"<p>We received your payment of <strong>{Money(payment.Amount)}</strong> ({H(reference)}). " +
                $"Your enrollment in <strong>{H(e.Course.Title)}</strong> is confirmed.</p>" +
                $"<p>Your instructor is {H(e.Tutor.FirstName)} {H(e.Tutor.LastName)}. You will receive an email with the link to connect to your lesson.</p>" +
                LessonsBlock(e, payment, showStart: true) +
                $"<p>{H(_instructions.SchoolName)}</p>";

            await SafeSendAsync(e.Student.Email, "Your enrollment is confirmed", student);

            if (!string.IsNullOrWhiteSpace(e.Tutor.Email))
            {
                var tutor =
                    $"<p>Hi {H(e.Tutor.FirstName)},</p>" +
                    $"<p>The enrollment of {H(e.Student.FirstName)} {H(e.Student.LastName)} in <strong>{H(e.Course.Title)}</strong> is confirmed and paid. " +
                    $"Please contact the student at {H(e.Student.Email)} within 24 hours to schedule the first lesson.</p>" +
                    LessonsBlock(e, payment, showStart: true, includeCharged: false);

                await SafeSendAsync(e.Tutor.Email, $"Enrollment confirmed: {e.Course.Title}", tutor);
            }
        }

        private static string AmountToPay(Payment payment)
        {
            var price = new PriceBreakdown(payment.Subtotal, payment.GstAmount, payment.RstAmount);
            var html = new StringBuilder();
            html.Append("<h3>Amount to pay</h3>");
            html.Append("<table cellpadding=\"4\">");
            html.Append($"<tr><td>{H(PriceLabel(payment))}</td><td align=\"right\">{Money(price.Subtotal)}</td></tr>");
            html.Append($"<tr><td>GST ({Percent(PriceBreakdown.GstRate)})</td><td align=\"right\">{Money(price.Gst)}</td></tr>");
            html.Append($"<tr><td>Retail sales tax ({Percent(PriceBreakdown.RstRate)})</td><td align=\"right\">{Money(price.Rst)}</td></tr>");
            html.Append($"<tr><td><strong>Total</strong></td><td align=\"right\"><strong>{Money(price.Total)}</strong></td></tr>");
            html.Append("</table>");
            return html.ToString();
        }

        private string HowToPay(string reference, bool confirmsEnrollment)
        {
            var html = new StringBuilder();
            html.Append("<h3>Pay by e-transfer or bank transfer</h3>");
            html.Append("<table cellpadding=\"4\">");
            html.Append($"<tr><td>E-transfer to</td><td>{H(_instructions.PaymentsEmail)}</td></tr>");
            html.Append($"<tr><td>Account holder</td><td>{H(_instructions.AccountHolder)}</td></tr>");
            html.Append($"<tr><td>Institution</td><td>{H(_instructions.Institution)}</td></tr>");
            html.Append($"<tr><td>Transit</td><td>{H(_instructions.Transit)}</td></tr>");
            html.Append($"<tr><td>Account number</td><td>{H(_instructions.AccountNumber)}</td></tr>");
            html.Append($"<tr><td>Reference (please include it)</td><td><strong>{reference}</strong></td></tr>");
            html.Append("</table>");

            if (_gateway.IsConfigured)
            {
                html.Append("<h3>Or pay by debit or credit card</h3>");
                html.Append("<p>Sign in, open <strong>My Courses</strong> and click <strong>Pay by card</strong>. ");
                html.Append(confirmsEnrollment
                    ? "The payment is checked automatically and your enrollment is confirmed right away, so you do not need to send a receipt.</p>"
                    : "The payment is checked automatically, so you do not need to send a receipt.</p>");
            }

            return html.ToString();
        }

        private static string MonthName(Payment payment)
            => BillingCalendar.PeriodLabel(payment, DateOnly.FromDateTime(payment.CreatedAt).ToString("MMMM yyyy", CultureInfo.InvariantCulture));

        /// <summary>
        /// For the first payment, the start date in large text; then the weekly lessons, and the classes this payment covers
        /// date by date, so the student knows exactly what they are charged for. Nothing is written for enrollments made
        /// before lessons existed.
        /// </summary>
        private static string LessonsBlock(Enrollment e, Payment payment, bool showStart, bool includeCharged = true)
        {
            if (e.FirstClassDate == null || e.Lessons.Count == 0)
            {
                return string.Empty;
            }

            var html = new StringBuilder();

            if (showStart)
            {
                html.Append($"<p style=\"font-size:1.15em\">Your first class is on <strong>{LongDate(e.FirstClassDate.Value)}</strong>.</p>");
                html.Append("<p>Classes always start the week after you enroll. All times are Winnipeg time.</p>");
            }
            else
            {
                html.Append("<p>All times are Winnipeg time.</p>");
            }

            html.Append("<h3>Your weekly lessons</h3><ul>");

            foreach (var line in WeeklySchedule.DescribeLessons(e.Lessons))
            {
                html.Append($"<li>{H(line)}</li>");
            }

            html.Append("</ul>");

            if (includeCharged && payment.PeriodStart != null && payment.PeriodEnd != null)
            {
                var lessons = e.Lessons.Select(l => new LessonInput(l.Day, l.StartMinute, l.DurationMinutes)).ToList();
                var sessions = BillingCalendar.Sessions(lessons, payment.PeriodStart.Value, payment.PeriodEnd.Value);

                html.Append($"<h3>Lessons you are paying for ({BillingCalendar.PeriodLabel(payment.PeriodStart.Value, payment.PeriodEnd.Value)})</h3>");
                html.Append("<table cellpadding=\"4\">");

                foreach (var session in sessions)
                {
                    html.Append($"<tr><td>{LongDate(session.Date)}</td><td>{H(WeeklySchedule.FormatTime(session.StartMinute))} to {H(WeeklySchedule.FormatTime(session.EndMinute))}</td><td>{H(WeeklySchedule.FormatDuration(session.DurationMinutes))}</td></tr>");
                }

                html.Append("</table>");
                html.Append($"<p>{H(PriceLabel(payment))}. Each calendar month is charged separately, for the lessons scheduled in that month.</p>");
            }

            return html.ToString();
        }

        /// <summary>"4 hours at $200.00 an hour"; older payments, made before billing by the hour, say "Course price".</summary>
        private static string PriceLabel(Payment payment)
        {
            if (payment.PeriodStart == null || payment.Hours <= 0)
            {
                return "Course price";
            }

            return $"Lessons: {WeeklySchedule.FormatDuration((int)(payment.Hours * 60))} at {Money(payment.HourlyRate)} an hour";
        }

        private static string LongDate(DateOnly date) => date.ToString("dddd, MMMM d, yyyy", CultureInfo.InvariantCulture);

        private async Task SafeSendAsync(string to, string subject, string body)
        {
            try
            {
                await _delivery.SendAsync(to, subject, body);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Could not send the email \"{Subject}\"", subject);
            }
        }

        private static string H(string? text) => WebUtility.HtmlEncode(text ?? string.Empty);

        private static string Money(decimal amount) => "$" + amount.ToString("N2", CultureInfo.InvariantCulture);

        private static string Percent(decimal rate) => (rate * 100).ToString("0.##", CultureInfo.InvariantCulture) + "%";
    }
}
