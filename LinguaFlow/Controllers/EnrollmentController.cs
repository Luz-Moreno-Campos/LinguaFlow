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
        private readonly LessonBookingService _booking;

        public EnrollmentController(
            EnrollmentService enrollmentService,
            CourseService courseService,
            StudentService studentService,
            TutorService tutorService,
            NotificationService notifications,
            LessonBookingService booking)
        {
            _booking = booking;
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

        /// <summary>The page where the student picks their weekly lessons from the tutor's free times.</summary>
        [Authorize(Roles = "Student")]
        [HttpGet]
        public IActionResult Lessons(int tutorId, int courseId)
        {
            var tutor = _tutorService.GetById(tutorId);

            if (tutor == null)
                return NotFound();

            if (courseId <= 0)
            {
                TempData["CourseError"] = "Please select a course before enrolling with a tutor.";
                return RedirectToAction("ByLanguage", "Tutor", new { id = tutor.LanguageId });
            }

            var course = _courseService.GetById(courseId);

            if (course == null)
                return NotFound();

            return View(BuildLessonsPage(tutor, course, new List<LessonInputRow>(), new List<string>()));
        }

        [Authorize(Roles = "Student")]
        [HttpPost]
        public async Task<IActionResult> Enroll(int tutorId, int courseId, List<LessonInputRow> lessons)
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

            var inputs = new List<LessonInput>();
            var incomplete = false;

            foreach (var row in lessons ?? new List<LessonInputRow>())
            {
                if (row.Day == null && row.StartMinute == null && row.DurationMinutes == null)
                {
                    continue;
                }

                if (row.Day == null || row.StartMinute == null || row.DurationMinutes == null)
                {
                    incomplete = true;
                    continue;
                }

                inputs.Add(new LessonInput(row.Day.Value, row.StartMinute.Value, row.DurationMinutes.Value));
            }

            var result = incomplete
                ? EnrollResult.InvalidLessons(new[] { "Fill in the day, the start time and the length of every lesson, or clear the row." })
                : _enrollmentService.Enroll(student.Id, courseId, tutorId, inputs);

            switch (result.Error)
            {
                case EnrollmentError.None:
                    await _notifications.SendEnrollmentRequestedAsync(result.Enrollment!.Id);
                    return RedirectToAction("Success", new { tutorId, courseId, enrollmentId = result.Enrollment!.Id });

                case EnrollmentError.AlreadyEnrolled:
                    TempData["EnrolmentError"] = "You are already enrolled in this course.";
                    return tutorsPage;

                case EnrollmentError.InvalidLessons:
                    var course = _courseService.GetById(courseId);
                    return course == null
                        ? NotFound()
                        : View("Lessons", BuildLessonsPage(tutor, course, lessons ?? new List<LessonInputRow>(), result.LessonErrors.ToList()));

                default:
                    return NotFound();
            }
        }

        private ChooseLessonsViewModel BuildLessonsPage(Tutor tutor, Course course, List<LessonInputRow> rows, List<string> errors)
        {
            return new ChooseLessonsViewModel
            {
                TutorId = tutor.Id,
                TutorName = $"{tutor.FirstName} {tutor.LastName}",
                CourseId = course.Id,
                CourseTitle = course.Title,
                HourlyRate = course.HourlyRate,
                FreeTimes = _booking.GetFreeIntervals(tutor.Id),
                Lessons = rows,
                Errors = errors
            };
        }

        [Authorize(Roles = "Student")]
        [HttpGet]
        public IActionResult Success(int tutorId, int courseId, int enrollmentId)
        {
            var tutor = _tutorService.GetById(tutorId);
            var course = _courseService.GetById(courseId);
            var enrollment = _enrollmentService.GetById(enrollmentId);

            // A student only sees the enrollments that are theirs.
            if (tutor == null || course == null || enrollment == null
                || !string.Equals(enrollment.Student.Email, User.Identity?.Name, StringComparison.OrdinalIgnoreCase))
                return NotFound();

            var vm = new EnrollmentSuccessViewModel
            {
                Tutor = tutor,
                Course = course,
                FirstClassDate = enrollment.FirstClassDate,
                Lessons = WeeklySchedule.DescribeLessons(enrollment.Lessons),
                Amount = enrollment.FirstPayment!.Amount,
                PeriodStart = enrollment.FirstPayment.PeriodStart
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
                FirstClassDate = e.FirstClassDate,
                Lessons = WeeklySchedule.DescribeLessons(e.Lessons),
                Payments = e.Payments.OrderBy(p => p.Id).Select(p => new EnrollmentPaymentRowViewModel
                {
                    Label = PaymentLabel(p),
                    Amount = p.Amount,
                    Status = p.Status,
                    TutorFee = e.TutorFees.Where(f => f.PaymentId == p.Id).Sum(f => f.FeeAmount)
                }).ToList(),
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
                case StatusChangeOutcome.TimesTaken:
                    TempData["ErrorMessage"] = "This enrollment was not brought back: its lesson times were taken in the meantime. " +
                        "The student has to choose new times for the lessons by enrolling again.";
                    break;
                default:
                    TempData["ErrorMessage"] = "The status could not be updated.";
                    break;
            }

            return RedirectToAction("Index");
        }

        /// <summary>The month a payment covers, for example "March 2026"; payments made before billing by the hour have none.</summary>
        private static string PaymentLabel(Payment payment)
            => payment.PeriodEnd?.ToString("MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture) ?? "Payment";
    }
}
