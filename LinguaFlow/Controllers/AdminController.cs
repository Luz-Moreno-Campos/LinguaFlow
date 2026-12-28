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
        private readonly TimeProvider _clock;

        public AdminController(
            AdminService adminService,
            PaymentService paymentService,
            TutorFeeService tutorFeeService,
            NotificationService notifications,
            InvoiceService invoiceService,
            TimeProvider clock)
        {
            _invoiceService = invoiceService;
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
            var vm = new AdminPaymentsViewModel
            {
                Payments = _paymentService.GetAll().Select(p => new PaymentRowViewModel
                {
                    Id = p.Id,
                    StudentName = p.Enrollment.Student.FirstName + " " + p.Enrollment.Student.LastName,
                    CourseTitle = p.Enrollment.Course.Title,
                    Period = PeriodLabel(p.PeriodEnd),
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
                    Period = PeriodLabel(f.Payment.PeriodEnd),
                    Amount = f.FeeAmount,
                    Status = f.Status,
                    CreatedAt = f.CreatedAt,
                    PaidAt = f.PaidAt
                }).ToList(),
                InvoiceMonths = InvoiceMonthOptions()
            };

            return View(vm);
        }

        /// <summary>
        /// Creates the invoices of one month for every confirmed enrollment and emails them to the students.
        /// The month comes from the list on the page ("2027-01").
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateInvoices(string month)
        {
            if (!InvoiceMonthOptions().Any(m => m.Value == month))
            {
                TempData["ErrorMessage"] = "Choose one of the months in the list.";
                return RedirectToAction(nameof(Payments));
            }

            var year = int.Parse(month.AsSpan(0, 4));
            var number = int.Parse(month.AsSpan(5, 2));
            var label = new DateOnly(year, number, 1).ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture);

            var run = _invoiceService.CreateForMonth(year, number);

            if (run.CreatedByAnotherRequest)
            {
                TempData["ErrorMessage"] = $"The invoices for {label} were just created by another request. Reload the page to see them.";
                return RedirectToAction(nameof(Payments));
            }

            foreach (var paymentId in run.PaymentIds)
            {
                await _notifications.SendInvoiceAsync(paymentId);
            }

            var skipped = new List<string>();
            if (run.AlreadyInvoiced > 0) skipped.Add($"{run.AlreadyInvoiced} already charged for that month");
            if (run.NoClasses > 0) skipped.Add($"{run.NoClasses} with no class that month");
            if (run.NoLessons > 0) skipped.Add($"{run.NoLessons} made before lessons existed");

            var text = run.Created == 0
                ? $"No invoices were created for {label}."
                : $"{run.Created} invoice(s) created for {label} and emailed to the students.";

            if (skipped.Count > 0)
            {
                text += " Skipped: " + string.Join(", ", skipped) + ".";
            }

            TempData[run.Created == 0 ? "ErrorMessage" : "SuccessMessage"] = text;

            return RedirectToAction(nameof(Payments));
        }

        /// <summary>This month and the next two (Winnipeg time), the next month first selected.</summary>
        private List<InvoiceMonthOption> InvoiceMonthOptions()
        {
            var today = WinnipegTime.DateOf(_clock.GetUtcNow());
            var first = new DateOnly(today.Year, today.Month, 1);

            return Enumerable.Range(0, 3)
                .Select(i => first.AddMonths(i))
                .Select(d => new InvoiceMonthOption(
                    d.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture),
                    d.ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture),
                    Selected: d == first.AddMonths(1)))
                .ToList();
        }

        private static string PeriodLabel(DateOnly? periodEnd)
            => periodEnd?.ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;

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
