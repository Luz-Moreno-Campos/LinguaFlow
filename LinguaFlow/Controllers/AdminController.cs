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

        public AdminController(
            AdminService adminService,
            PaymentService paymentService,
            TutorFeeService tutorFeeService,
            NotificationService notifications)
        {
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
                    Amount = f.FeeAmount,
                    Status = f.Status,
                    CreatedAt = f.CreatedAt,
                    PaidAt = f.PaidAt
                }).ToList()
            };

            return View(vm);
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
                    TempData["SuccessMessage"] = "Payment marked as received and the enrollment confirmed.";
                    await _notifications.SendPaymentReceivedAsync(_paymentService.GetEnrollmentId(id));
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
