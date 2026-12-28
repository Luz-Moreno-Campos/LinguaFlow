using LinguaFlow.BLL;
using LinguaFlow.Models;
using LinguaFlow.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using LinguaFlowUI.Schedules;

namespace LinguaFlowUI.Controllers
{
    /// <summary>
    /// The pages of a logged-in tutor. The tutor is always found from the login (the email of the
    /// account), never from an id in the address, so a tutor can only see their own data.
    /// </summary>
    [Authorize(Roles = "Tutor")]
    public class TutorPanelController : Controller
    {
        private readonly TutorService _tutorService;
        private readonly EnrollmentService _enrollmentService;
        private readonly TutorFeeService _tutorFeeService;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly TutorScheduleService _scheduleService;

        public TutorPanelController(
            TutorService tutorService,
            EnrollmentService enrollmentService,
            TutorFeeService tutorFeeService,
            UserManager<IdentityUser> userManager,
            TutorScheduleService scheduleService)
        {
            _scheduleService = scheduleService;
            _tutorService = tutorService;
            _enrollmentService = enrollmentService;
            _tutorFeeService = tutorFeeService;
            _userManager = userManager;
        }

        private Tutor? CurrentTutor()
        {
            var email = User.Identity?.Name;
            return string.IsNullOrEmpty(email) ? null : _tutorService.GetByEmail(email);
        }

        [HttpGet]
        public IActionResult MyStudents()
        {
            var tutor = CurrentTutor();

            if (tutor == null)
                return NotFound();

            var vm = _enrollmentService.GetByTutorId(tutor.Id).Select(e => new TutorStudentViewModel
            {
                EnrollmentId = e.Id,
                StudentName = e.Student.FirstName + " " + e.Student.LastName,
                StudentEmail = e.Student.Email,
                CourseTitle = e.Course.Title,
                EnrollmentDate = e.EnrollmentDate,
                Status = e.Status,
                FirstClassDate = e.FirstClassDate,
                Lessons = WeeklySchedule.DescribeLessons(e.Lessons)
            }).ToList();

            return View(vm);
        }

        [HttpGet]
        public IActionResult MyFees()
        {
            var tutor = CurrentTutor();

            if (tutor == null)
                return NotFound();

            var fees = _tutorFeeService.GetByTutorId(tutor.Id);

            var vm = new TutorFeesPageViewModel
            {
                Fees = fees.Select(f => new TutorFeeViewModel
                {
                    StudentName = f.Enrollment.Student.FirstName + " " + f.Enrollment.Student.LastName,
                    CourseTitle = f.Enrollment.Course.Title,
                    Period = f.Payment.PeriodEnd?.ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty,
                    FeeAmount = f.FeeAmount,
                    Status = f.Status,
                    CreatedAt = f.CreatedAt,
                    PaidAt = f.PaidAt
                }).ToList(),
                PendingTotal = fees.Where(f => f.Status == "Pending").Sum(f => f.FeeAmount),
                PaidTotal = fees.Where(f => f.Status == "Paid").Sum(f => f.FeeAmount)
            };

            return View(vm);
        }

        [HttpGet]
        public IActionResult MyProfile()
        {
            var tutor = CurrentTutor();

            if (tutor == null)
                return NotFound();

            return View(new TutorProfileViewModel
            {
                Id = tutor.Id,
                FirstName = tutor.FirstName,
                LastName = tutor.LastName,
                Email = tutor.Email ?? string.Empty,
                LanguageName = tutor.Language?.Name ?? string.Empty,
                Bio = tutor.Bio,
                Schedule = tutor.AvailabilitySlots.ToList()
            });
        }

        [HttpGet]
        public IActionResult EditProfile()
        {
            var tutor = CurrentTutor();

            if (tutor == null)
                return NotFound();

            return View(new TutorEditProfileViewModel
            {
                Id = tutor.Id,
                FirstName = tutor.FirstName,
                LastName = tutor.LastName,
                Email = tutor.Email ?? string.Empty,
                Bio = tutor.Bio,
                Blocks = ScheduleForm.ToRows(tutor.AvailabilitySlots)
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditProfile(TutorEditProfileViewModel model)
        {
            var tutor = CurrentTutor();

            if (tutor == null)
                return NotFound();

            // Name and email are shown but only an admin changes them; the form never decides who is edited.
            model.Id = tutor.Id;
            model.FirstName = tutor.FirstName;
            model.LastName = tutor.LastName;
            model.Email = tutor.Email ?? string.Empty;

            if (!string.IsNullOrEmpty(model.NewPassword) && string.IsNullOrEmpty(model.CurrentPassword))
            {
                ModelState.AddModelError("CurrentPassword", "Current password is required to set a new password.");
            }

            var schedule = ScheduleForm.Validate(_scheduleService, model.Blocks, ModelState);

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            if (!string.IsNullOrEmpty(model.CurrentPassword) && !string.IsNullOrEmpty(model.NewPassword))
            {
                var identityUser = await _userManager.FindByEmailAsync(model.Email);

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

            tutor.Bio = model.Bio;
            _tutorService.UpdateTutor(tutor);
            _scheduleService.Replace(tutor.Id, schedule.Blocks.Select(b => new BlockInput(b.Day, b.StartMinute, b.EndMinute)));

            TempData["SuccessMessage"] = "Profile updated successfully!";

            return RedirectToAction(nameof(MyProfile));
        }
    }
}
