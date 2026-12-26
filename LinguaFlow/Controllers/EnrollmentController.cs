using LinguaFlow.BLL;
using LinguaFlow.Models;
using LinguaFlow.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LinguaFlowUI.Controllers
{
    public class EnrollmentController : Controller
    {
        private readonly EnrollmentService _enrollmentService;
        private readonly CourseService _courseService;
        private readonly StudentService _studentService;
        private readonly TutorService _tutorService;
        private readonly NotificationService _notifications;

        public EnrollmentController(
            EnrollmentService enrollmentService,
            CourseService courseService,
            StudentService studentService,
            TutorService tutorService,
            NotificationService notifications)
        {
            _notifications = notifications;
            _enrollmentService = enrollmentService;
            _courseService = courseService;
            _studentService = studentService;
            _tutorService = tutorService;
        }

        [Authorize(Roles = "Admin")]
        public IActionResult Index(string student, string tutor, int? course, string status)
        {
            IEnumerable<Enrollment> enrollments;

            if (!string.IsNullOrWhiteSpace(student))
            {
                enrollments = _enrollmentService.SearchByStudent(student);
            }
            else if (!string.IsNullOrWhiteSpace(tutor))
            {
                enrollments = _enrollmentService.SearchByTutor(tutor);
            }
            else
            {
                enrollments = _enrollmentService.GetAll();
            }

            if (course.HasValue && course.Value > 0)
            {
                enrollments = enrollments.Where(e => e.CourseId == course.Value);
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                enrollments = enrollments.Where(e => e.Status == status);
            }

            var courses = _courseService.GetAll();

            var vm = new EnrollmentIndexViewModel
            {
                StudentSearch = student,
                TutorSearch = tutor,
                CourseSearch = course,
                StatusSearch = status,
                Courses = courses,
                Enrollments = enrollments.Select(e => new EnrollmentListViewModel
                {
                    Id = e.Id,
                    StudentName = e.Student != null ? $"{e.Student.FirstName} {e.Student.LastName}" : "N/A",
                    TutorName = e.Tutor != null ? $"{e.Tutor.FirstName} {e.Tutor.LastName}" : "N/A",
                    CourseTitle = e.Course?.Title ?? "N/A",
                    EnrollmentDate = e.EnrollmentDate,
                    Status = e.Status
                }).ToList()
            };

            return View(vm);
        }

        [Authorize(Roles = "Student")]
        [HttpPost]
        public async Task<IActionResult> Enroll(int tutorId, int courseId)
        {
            var tutor = _tutorService.GetById(tutorId);

            if (tutor == null)
                return NotFound();

            // Errors are shown on the page where the student chose the tutor.
            var tutorsPage = RedirectToAction("ByLanguage", "Tutor", new { id = tutor.LanguageId });

            if (courseId <= 0)
            {
                TempData["CourseError"] = "Please select a course before enrolling with a tutor.";
                return tutorsPage;
            }

            var student = _studentService.GetByEmail(User.Identity?.Name ?? string.Empty);

            if (student == null)
                return Unauthorized();

            var result = _enrollmentService.Enroll(student.Id, courseId, tutorId);

            switch (result.Error)
            {
                case EnrollmentError.None:
                    await _notifications.SendEnrollmentRequestedAsync(result.Enrollment!.Id);
                    return RedirectToAction("Success", new { tutorId, courseId });

                case EnrollmentError.AlreadyEnrolled:
                    TempData["EnrolmentError"] = "You are already enrolled in this course.";
                    return tutorsPage;

                default:
                    return NotFound();
            }
        }

        [Authorize(Roles = "Student")]
        [HttpGet]
        public IActionResult Success(int tutorId, int courseId)
        {
            var tutor = _tutorService.GetById(tutorId);
            var course = _courseService.GetById(courseId);

            if (tutor == null || course == null)
                return NotFound();

            var vm = new EnrollmentSuccessViewModel
            {
                Tutor = tutor,
                Course = course
            };

            return View(vm);
        }

        [Authorize(Roles = "Admin")]
        public IActionResult Details(int id)
        {
            var e = _enrollmentService.GetById(id);

            if (e == null)
                return NotFound();

            var vm = new EnrollmentDetailsViewModel
            {
                Id = e.Id,
                StudentName = e.Student.FirstName + " " + e.Student.LastName,
                TutorName = e.Tutor.FirstName + " " + e.Tutor.LastName,
                CourseTitle = e.Course.Title,
                EnrollmentDate = e.EnrollmentDate,
                Status = e.Status,
                Payment = e.Payment?.Amount ?? 0,
                TutorFee = e.TutorFee?.FeeAmount ?? 0,
                History = e.StatusChanges
                    .OrderByDescending(c => c.ChangedAt)
                    .Select(c => new StatusChangeViewModel
                    {
                        ChangedAt = c.ChangedAt,
                        ChangedBy = c.ChangedBy,
                        FromStatus = c.FromStatus,
                        ToStatus = c.ToStatus,
                        Reason = c.Reason
                    }).ToList()
            };

            return View(vm);
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        public IActionResult UpdateStatus(int id, string status, string reason)
        {
            switch (_enrollmentService.ChangeStatusByAdmin(id, status, reason, User.Identity?.Name ?? string.Empty))
            {
                case StatusChangeOutcome.Updated:
                    TempData["SuccessMessage"] = "Status updated and the change was logged.";
                    break;
                case StatusChangeOutcome.NotFound:
                    return NotFound();
                case StatusChangeOutcome.ReasonRequired:
                    TempData["ErrorMessage"] = $"Write the reason for the change (up to {EnrollmentService.MaxReasonLength} characters).";
                    break;
                case StatusChangeOutcome.Unchanged:
                    TempData["ErrorMessage"] = "The enrollment already has that status.";
                    break;
                default:
                    TempData["ErrorMessage"] = "The status could not be updated.";
                    break;
            }

            return RedirectToAction("Index");
        }
    }
}
