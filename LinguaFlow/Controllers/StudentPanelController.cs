using LinguaFlow.BLL;
using LinguaFlow.Models;
using LinguaFlow.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace LinguaFlowUI.Controllers
{
    [Authorize(Roles = "Student")]
    public class StudentPanelController : Controller
    {
        private readonly EnrollmentService _enrollmentService;
        private readonly StudentService _studentService;
        private readonly UserManager<IdentityUser> _userManager;

        public StudentPanelController(
            EnrollmentService enrollmentService,
            StudentService studentService,
            UserManager<IdentityUser> userManager)
        {
            _enrollmentService = enrollmentService;
            _studentService = studentService;
            _userManager = userManager;
        }

        public IActionResult MyCourses()
        {
            var email = User.Identity?.Name;
            var student = _studentService.GetByEmail(email);

            if (student == null)
                return NotFound();

            var enrollments = _enrollmentService.GetByStudentId(student.Id);

            var vm = enrollments.Select(e => new StudentCourseViewModel
            {
                EnrollmentId = e.Id,
                CourseTitle = e.Course.Title,
                TutorName = e.Tutor.FirstName + " " + e.Tutor.LastName,
                EnrollmentDate = e.EnrollmentDate,
                Status = e.Status,
                PaymentReceived = e.Payment?.Status == PaymentStatus.Paid,
                Amount = e.Payment?.Amount ?? 0m
            }).ToList();

            return View(vm);
        }

        [HttpPost]
        public IActionResult ConfirmEnrollment(int enrollmentId, bool accept)
        {
            var student = _studentService.GetByEmail(User.Identity?.Name ?? string.Empty);

            if (student == null)
                return NotFound();

            // Students can only answer their own enrollments.
            switch (_enrollmentService.RespondToEnrollment(student.Id, enrollmentId, accept))
            {
                case RespondOutcome.NotFound:
                    return NotFound();

                case RespondOutcome.NotPending:
                    TempData["ErrorMessage"] = "This enrollment is not waiting for your answer.";
                    break;

                case RespondOutcome.PaymentRequired:
                    TempData["ErrorMessage"] = "You can confirm once we have received your payment.";
                    break;
            }

            return RedirectToAction("MyCourses");
        }

        [HttpGet]
        public IActionResult MyProfile()
        {
            var email = User.Identity?.Name;
            var student = _studentService.GetByEmail(email);

            if (student == null)
                return NotFound();

            var vm = new StudentProfileViewModel
            {
                Id = student.Id,
                FirstName = student.FirstName,
                LastName = student.LastName,
                Email = student.Email
            };

            return View(vm);
        }

        [HttpGet]
        public IActionResult EditProfile()
        {
            var email = User.Identity?.Name;
            var student = _studentService.GetByEmail(email);

            if (student == null)
                return NotFound();

            var vm = new StudentEditProfileViewModel
            {
                Id = student.Id,
                FirstName = student.FirstName,
                LastName = student.LastName,
                Email = student.Email
            };

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditProfile(StudentEditProfileViewModel model)
        {
            if (!string.IsNullOrEmpty(model.NewPassword) && string.IsNullOrEmpty(model.CurrentPassword))
            {
                ModelState.AddModelError("CurrentPassword", "Current password is required to set a new password.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var email = User.Identity?.Name;
            var student = _studentService.GetByEmail(email);

            if (student == null)
                return NotFound();

            // Updating password (the password lives only in the Identity account)
            if (!string.IsNullOrEmpty(model.CurrentPassword) && !string.IsNullOrEmpty(model.NewPassword))
            {
                var identityUser = await _userManager.FindByEmailAsync(email);

                if (identityUser != null)
                {
                    var result = await _userManager.ChangePasswordAsync(identityUser, model.CurrentPassword, model.NewPassword);

                    if (!result.Succeeded)
                    {
                        foreach (var error in result.Errors)
                        {
                            ModelState.AddModelError(string.Empty, error.Description);
                        }

                        return View(model);
                    }
                }
            }

            student.FirstName = model.FirstName;
            student.LastName = model.LastName;

            _studentService.UpdateStudent(student);

            TempData["SuccessMessage"] = "Profile updated successfully!";

            return RedirectToAction(nameof(MyProfile));
        }
    }
}
