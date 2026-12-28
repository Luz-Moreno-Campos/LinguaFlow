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

        /// <summary>The code the student writes on the e-transfer so the admin can match it to an enrollment.</summary>
        public static string ReferenceFor(int enrollmentId)
        {
            return "LF-" + enrollmentId.ToString("D5", CultureInfo.InvariantCulture);
        }

        /// <summary>After enrolling: the payment details go to the student and a heads-up goes to the tutor.</summary>
        public async Task SendEnrollmentRequestedAsync(int enrollmentId)
        {
            var e = _enrollments.GetById(enrollmentId);
            if (e == null) return;

            var reference = ReferenceFor(e.Id);
            var price = new PriceBreakdown(e.Payment.Subtotal, e.Payment.GstAmount, e.Payment.RstAmount);

            var student = new StringBuilder();
            student.Append($"<p>Hi {H(e.Student.FirstName)},</p>");
            student.Append($"<p>Thank you for enrolling in <strong>{H(e.Course.Title)}</strong> with {H(e.Tutor.FirstName)} {H(e.Tutor.LastName)}. ");
            student.Append("To complete your enrollment, please make your payment.</p>");
            student.Append(LessonsBlock(e));
            student.Append("<h3>Amount to pay</h3>");
            student.Append("<table cellpadding=\"4\">");
            student.Append($"<tr><td>{H(PriceLabel(e.Payment))}</td><td align=\"right\">{Money(price.Subtotal)}</td></tr>");
            student.Append($"<tr><td>GST ({Percent(PriceBreakdown.GstRate)})</td><td align=\"right\">{Money(price.Gst)}</td></tr>");
            student.Append($"<tr><td>Retail sales tax ({Percent(PriceBreakdown.RstRate)})</td><td align=\"right\">{Money(price.Rst)}</td></tr>");
            student.Append($"<tr><td><strong>Total</strong></td><td align=\"right\"><strong>{Money(price.Total)}</strong></td></tr>");
            student.Append("</table>");
            student.Append("<h3>Pay by e-transfer or bank transfer</h3>");
            student.Append("<table cellpadding=\"4\">");
            student.Append($"<tr><td>E-transfer to</td><td>{H(_instructions.PaymentsEmail)}</td></tr>");
            student.Append($"<tr><td>Account holder</td><td>{H(_instructions.AccountHolder)}</td></tr>");
            student.Append($"<tr><td>Institution</td><td>{H(_instructions.Institution)}</td></tr>");
            student.Append($"<tr><td>Transit</td><td>{H(_instructions.Transit)}</td></tr>");
            student.Append($"<tr><td>Account number</td><td>{H(_instructions.AccountNumber)}</td></tr>");
            student.Append($"<tr><td>Reference (please include it)</td><td><strong>{reference}</strong></td></tr>");
            student.Append("</table>");
            if (_gateway.IsConfigured)
            {
                student.Append("<h3>Or pay by debit or credit card</h3>");
                student.Append("<p>Sign in, open <strong>My Courses</strong> and click <strong>Pay by card</strong>. ");
                student.Append("The payment is checked automatically and your enrollment is confirmed right away, so you do not need to send a receipt.</p>");
            }

            student.Append("<h3>What happens next (e-transfer or bank transfer)</h3>");
            student.Append("<ol>");
            student.Append("<li>Make the payment.</li>");
            student.Append("<li><strong>Reply to this email with your payment receipt</strong> (a screenshot or PDF is fine).</li>");
            student.Append("<li>We check the payment and confirm your enrollment. You will receive an email confirming your enrollment.</li>");
            student.Append("<li>Your instructor will contact you within 24 hours to schedule your first lesson.</li>");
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
                    LessonsBlock(e, includeCharged: false);

                await SafeSendAsync(e.Tutor.Email, $"New enrollment request: {e.Course.Title}", tutor);
            }
        }

        /// <summary>After the admin records the payment: the student and the tutor are told the enrollment is confirmed.</summary>
        public async Task SendPaymentReceivedAsync(int enrollmentId)
        {
            var e = _enrollments.GetById(enrollmentId);
            if (e == null) return;

            var student =
                $"<p>Hi {H(e.Student.FirstName)},</p>" +
                $"<p>We received your payment of <strong>{Money(e.Payment.Amount)}</strong> ({H(NotificationService.ReferenceFor(e.Id))}). " +
                $"Your enrollment in <strong>{H(e.Course.Title)}</strong> is confirmed.</p>" +
                $"<p>Your instructor, {H(e.Tutor.FirstName)} {H(e.Tutor.LastName)}, will contact you within 24 hours to schedule your first lesson.</p>" +
                LessonsBlock(e) +
                $"<p>{H(_instructions.SchoolName)}</p>";

            await SafeSendAsync(e.Student.Email, "Your enrollment is confirmed", student);

            if (!string.IsNullOrWhiteSpace(e.Tutor.Email))
            {
                var tutor =
                    $"<p>Hi {H(e.Tutor.FirstName)},</p>" +
                    $"<p>The enrollment of {H(e.Student.FirstName)} {H(e.Student.LastName)} in <strong>{H(e.Course.Title)}</strong> is confirmed and paid. " +
                    $"Please contact the student at {H(e.Student.Email)} within 24 hours to schedule the first lesson.</p>" +
                    LessonsBlock(e, includeCharged: false);

                await SafeSendAsync(e.Tutor.Email, $"Enrollment confirmed: {e.Course.Title}", tutor);
            }
        }

        /// <summary>
        /// The start date in large text, the weekly lessons, and the classes this payment covers date by date,
        /// so the student knows exactly what they are charged for. Nothing is written for enrollments made before lessons existed.
        /// </summary>
        private static string LessonsBlock(Enrollment e, bool includeCharged = true)
        {
            if (e.FirstClassDate == null || e.Lessons.Count == 0)
            {
                return string.Empty;
            }

            var html = new StringBuilder();
            html.Append($"<p style=\"font-size:1.15em\">Your first class is on <strong>{LongDate(e.FirstClassDate.Value)}</strong>.</p>");
            html.Append("<p>Classes always start the week after you enroll. All times are Winnipeg time.</p>");
            html.Append("<h3>Your weekly lessons</h3><ul>");

            foreach (var line in WeeklySchedule.DescribeLessons(e.Lessons))
            {
                html.Append($"<li>{H(line)}</li>");
            }

            html.Append("</ul>");

            if (includeCharged && e.Payment.PeriodStart != null && e.Payment.PeriodEnd != null)
            {
                var lessons = e.Lessons.Select(l => new LessonInput(l.Day, l.StartMinute, l.DurationMinutes)).ToList();
                var sessions = BillingCalendar.Sessions(lessons, e.Payment.PeriodStart.Value, e.Payment.PeriodEnd.Value);

                html.Append($"<h3>Lessons you are paying for ({e.Payment.PeriodStart.Value.ToString("MMMM yyyy", CultureInfo.InvariantCulture)})</h3>");
                html.Append("<table cellpadding=\"4\">");

                foreach (var session in sessions)
                {
                    html.Append($"<tr><td>{LongDate(session.Date)}</td><td>{H(WeeklySchedule.FormatTime(session.StartMinute))} to {H(WeeklySchedule.FormatTime(session.EndMinute))}</td><td>{H(WeeklySchedule.FormatDuration(session.DurationMinutes))}</td></tr>");
                }

                html.Append("</table>");
                html.Append($"<p>{H(PriceLabel(e.Payment))}. Each calendar month is charged separately, for the lessons scheduled in that month.</p>");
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
