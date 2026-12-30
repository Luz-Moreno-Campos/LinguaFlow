using LinguaFlow.BLL;
using LinguaFlow.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LinguaFlowUI.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly AdminService _adminService;
        private readonly PaymentService _paymentService;
        private readonly TutorFeeService _tutorFeeService;
        private readonly NotificationService _notifications;
        private readonly InvoiceService _invoiceService;
        private readonly InvoiceExclusionService _exclusions;
        private readonly AutomaticInvoiceService _automatic;
        private readonly TimeProvider _clock;

        public AdminController(
            AdminService adminService,
            PaymentService paymentService,
            TutorFeeService tutorFeeService,
            NotificationService notifications,
            InvoiceService invoiceService,
            InvoiceExclusionService exclusions,
            AutomaticInvoiceService automatic,
            TimeProvider clock)
        {
            _invoiceService = invoiceService;
            _exclusions = exclusions;
            _automatic = automatic;
            _clock = clock;
            _notifications = notifications;
            _adminService = adminService;
            _paymentService = paymentService;
            _tutorFeeService = tutorFeeService;
        }

        public IActionResult Home()
        {
            var vm = _adminService.GetAdminHomeMetrics();
            return View(vm);
        }

        public IActionResult Payments()
        {
            var automatic = _automatic.GetSettings();
            var lastRun = _automatic.LastRun();
            var vm = new AdminPaymentsViewModel
            {
                AutomaticEnabled = automatic.Enabled,
                AutomaticDay = automatic.DayOfMonth,
                AutomaticLastRun = lastRun == null
                    ? string.Empty
                    : $"{lastRun.Month.ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture)} was invoiced on {WinnipegTime.DateOf(new DateTimeOffset(DateTime.SpecifyKind(lastRun.RanAt, DateTimeKind.Utc))):yyyy-MM-dd}: "
                        + $"{lastRun.Created} created, {lastRun.LeftOut} left out by your reasons, {lastRun.AlreadyInvoiced + lastRun.NoClasses + lastRun.NoLessons} skipped.",
                Payments = _paymentService.GetAll().Select(p => new PaymentRowViewModel
                {
                    Id = p.Id,
                    StudentName = p.Enrollment.Student.FirstName + " " + p.Enrollment.Student.LastName,
                    CourseTitle = p.Enrollment.Course.Title,
                    Period = BillingCalendar.PeriodLabel(p),
                    EnrollmentStatus = p.Enrollment.Status,
                    Amount = p.Amount,
                    Status = p.Status,
                    Method = p.Method,
                    CreatedAt = p.CreatedAt,
                    PaidAt = p.PaidAt
                }).ToList(),
                Fees = _tutorFeeService.GetAll().Select(f => new TutorFeeRowViewModel
                {
                    Id = f.Id,
                    TutorName = f.Tutor.FirstName + " " + f.Tutor.LastName,
                    StudentName = f.Enrollment.Student.FirstName + " " + f.Enrollment.Student.LastName,
                    CourseTitle = f.Enrollment.Course.Title,
                    Period = BillingCalendar.PeriodLabel(f.Payment),
                    Amount = f.FeeAmount,
                    Status = f.Status,
                    CreatedAt = f.CreatedAt,
                    PaidAt = f.PaidAt
                }).ToList(),
                InvoiceMonths = InvoiceMonthOptions(),
                Exclusions = _exclusions.Recent().Select(x => new ExclusionRowViewModel
                {
                    Month = x.Month.ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture),
                    StudentName = x.Enrollment.Student.FirstName + " " + x.Enrollment.Student.LastName,
                    CourseTitle = x.Enrollment.Course.Title,
                    Reason = x.Reason,
                    RecordedAt = x.CreatedAt
                }).ToList()
            };

            return View(vm);
        }

        /// <summary>Switches the automatic monthly invoices on or off and sets the day they are created.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SetAutomaticInvoices(bool enabled, int day)
        {
            if (!_automatic.SaveSettings(enabled, day))
            {
                TempData["ErrorMessage"] = $"Choose a day from {AutomaticInvoiceService.FirstDay} to {AutomaticInvoiceService.LastDay}.";
            }
            else
            {
                TempData["SuccessMessage"] = enabled
                    ? $"Automatic invoices are on: the next month is invoiced on day {day} of each month."
                    : "Automatic invoices are off.";
            }

            return RedirectToAction(nameof(Payments));
        }

        /// <summary>
        /// The review list for one month ("2027-01"): every confirmed enrollment with a tick box, the period it would be
        /// charged for (the month by default) and the amount. Nothing is created here.
        /// </summary>
        [HttpGet]
        public IActionResult ReviewInvoices(string month)
        {
            if (!InvoiceMonthOptions().Any(m => m.Value == month))
            {
                TempData["ErrorMessage"] = "Choose one of the months in the list.";
                return RedirectToAction(nameof(Payments));
            }

            var requests = _invoiceService.DefaultRequests(int.Parse(month.AsSpan(0, 4)), int.Parse(month.AsSpan(5, 2)));

            // A student the admin already left out of this month starts unticked, with the saved reason.
            var saved = _exclusions.ReasonsForMonth(ParseMonth(month));
            var form = new InvoiceReviewForm
            {
                Month = month,
                Rows = requests.Select(r => new InvoiceRowForm
                {
                    EnrollmentId = r.EnrollmentId,
                    Include = !saved.ContainsKey(r.EnrollmentId),
                    FromMonth = month,
                    ToMonth = month,
                    Reason = saved.GetValueOrDefault(r.EnrollmentId)
                }).ToList()
            };

            return View(nameof(ReviewInvoices), BuildReview(form, new List<string>(), checkReasons: false, out _));
        }

        /// <summary>Shows the list again with the amounts worked out for the periods that were picked.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult RecalculateInvoices(InvoiceReviewForm form)
        {
            var errors = new List<string>();
            if (!IsValid(form, errors))
            {
                TempData["ErrorMessage"] = errors.First();
                return RedirectToAction(nameof(Payments));
            }

            return View(nameof(ReviewInvoices), BuildReview(form, new List<string>(), checkReasons: false, out _));
        }

        /// <summary>
        /// Creates the invoices of every ticked row and emails them to the students. A row that was unticked needs a
        /// reason; the reasons appear in the confirmation message and are kept, so they can be read later.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateInvoices(InvoiceReviewForm form)
        {
            var errors = new List<string>();
            if (!IsValid(form, errors))
            {
                TempData["ErrorMessage"] = errors.First();
                return RedirectToAction(nameof(Payments));
            }

            var review = BuildReview(form, errors, checkReasons: true, out var requests);

            if (errors.Count > 0)
            {
                review.Errors = errors;
                return View(nameof(ReviewInvoices), review);
            }

            var run = _invoiceService.Create(requests);

            if (run.CreatedByAnotherRequest)
            {
                TempData["ErrorMessage"] = "These invoices were just created by another request. Reload the page to see them.";
                return RedirectToAction(nameof(Payments));
            }

            // Keep the reasons of the students left out, and forget them for the students who are invoiced after all.
            _exclusions.Record(review.Rows
                .Where(r => r.Problem.Length == 0)
                .Select(r => new ExclusionDecision(
                    r.EnrollmentId,
                    ParseMonth(r.FromMonth),
                    ParseMonth(r.ToMonth),
                    r.Include ? null : r.Reason)));

            foreach (var paymentId in run.PaymentIds)
            {
                await _notifications.SendInvoiceAsync(paymentId);
            }

            var text = run.Created == 0
                ? "No invoices were created."
                : $"{run.Created} invoice(s) created and emailed to the students.";

            var excluded = review.Rows
                .Where(r => !r.Include && r.Problem.Length == 0)
                .Select(r => $"{r.Student} ({r.Reason.Trim()})")
                .ToList();
            if (excluded.Count > 0)
            {
                text += " Not invoiced by choice: " + string.Join("; ", excluded) + ".";
            }

            var skipped = new List<string>();
            if (run.AlreadyInvoiced > 0) skipped.Add($"{run.AlreadyInvoiced} already charged for that period");
            if (run.NoClasses > 0) skipped.Add($"{run.NoClasses} with no class in that period");
            if (run.NoLessons > 0) skipped.Add($"{run.NoLessons} made before lessons existed");
            if (skipped.Count > 0)
            {
                text += " Skipped: " + string.Join(", ", skipped) + ".";
            }

            TempData[run.Created == 0 ? "ErrorMessage" : "SuccessMessage"] = text;

            return RedirectToAction(nameof(Payments));
        }

        private bool IsValid(InvoiceReviewForm form, List<string> errors)
        {
            var allowed = InvoiceMonthOptions().Select(m => m.Value).ToHashSet();

            if (!allowed.Contains(form.Month)
                || form.Rows.Any(r => !allowed.Contains(r.FromMonth) || !allowed.Contains(r.ToMonth)))
            {
                errors.Add("Choose months from the list.");
                return false;
            }

            return true;
        }

        private InvoiceReviewViewModel BuildReview(InvoiceReviewForm form, List<string> errors, bool checkReasons, out List<InvoiceRequest> requests)
        {
            var requestList = form.Rows
                .DistinctBy(r => r.EnrollmentId)
                .Select(r => new InvoiceRequest(r.EnrollmentId, ParseMonth(r.FromMonth), ParseMonth(r.ToMonth)))
                .ToList();
            var lines = _invoiceService.Preview(requestList);
            var byEnrollment = form.Rows.GroupBy(r => r.EnrollmentId).ToDictionary(g => g.Key, g => g.First());

            var rows = new List<InvoiceReviewRowViewModel>();
            foreach (var line in lines)
            {
                var posted = byEnrollment[line.EnrollmentId];
                var canInvoice = line.Problem == null;
                var include = canInvoice && posted.Include;
                var reason = posted.Reason ?? string.Empty;
                var missing = checkReasons && canInvoice && !include && string.IsNullOrWhiteSpace(reason);

                if (missing)
                {
                    errors.Add($"Write the reason {line.StudentName} is not invoiced.");
                }

                if (reason.Length > 200)
                {
                    errors.Add($"The reason for {line.StudentName} is longer than 200 characters.");
                }

                rows.Add(new InvoiceReviewRowViewModel
                {
                    EnrollmentId = line.EnrollmentId,
                    Student = line.StudentName,
                    Course = line.CourseTitle,
                    Include = include,
                    FromMonth = posted.FromMonth,
                    ToMonth = posted.ToMonth,
                    Reason = reason,
                    ReasonMissing = missing,
                    Problem = line.ProblemText ?? string.Empty,
                    PeriodText = line.PeriodText,
                    Classes = line.Classes,
                    Hours = line.Hours,
                    Total = line.Total
                });
            }

            // Only the ticked rows that can be invoiced are created.
            requests = requestList
                .Where(r => rows.Any(row => row.EnrollmentId == r.EnrollmentId && row.Include))
                .ToList();

            return new InvoiceReviewViewModel
            {
                Month = form.Month,
                MonthLabel = ParseMonth(form.Month).ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture),
                Months = InvoiceMonthOptions(),
                Rows = rows,
                Errors = errors
            };
        }

        private static DateOnly ParseMonth(string value)
            => new(int.Parse(value.AsSpan(0, 4)), int.Parse(value.AsSpan(5, 2)), 1);

        /// <summary>This month and the next twelve (Winnipeg time), the next month first selected.</summary>
        private List<InvoiceMonthOption> InvoiceMonthOptions()
        {
            var today = WinnipegTime.DateOf(_clock.GetUtcNow());
            var first = new DateOnly(today.Year, today.Month, 1);

            return Enumerable.Range(0, 13)
                .Select(i => first.AddMonths(i))
                .Select(d => new InvoiceMonthOption(
                    d.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture),
                    d.ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture),
                    Selected: d == first.AddMonths(1)))
                .ToList();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkPaymentPaid(int id, string method)
        {
            switch (_paymentService.MarkAsPaid(id, method))
            {
                case MarkPaidOutcome.NotFound:
                    return NotFound();
                case MarkPaidOutcome.AlreadyPaid:
                    TempData["ErrorMessage"] = "This payment is already marked as received.";
                    break;
                case MarkPaidOutcome.InvalidMethod:
                    TempData["ErrorMessage"] = "Choose how the payment was made.";
                    break;
                default:
                    TempData["SuccessMessage"] = "Payment marked as received.";
                    await _notifications.SendPaymentReceivedAsync(id);
                    break;
            }

            return RedirectToAction(nameof(Payments));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult MarkFeePaid(int id)
        {
            switch (_tutorFeeService.MarkAsPaid(id))
            {
                case MarkPaidOutcome.NotFound:
                    return NotFound();
                case MarkPaidOutcome.AlreadyPaid:
                    TempData["ErrorMessage"] = "This fee is already marked as paid.";
                    break;
                default:
                    TempData["SuccessMessage"] = "Tutor fee marked as paid.";
                    break;
            }

            return RedirectToAction(nameof(Payments));
        }
    }
}
