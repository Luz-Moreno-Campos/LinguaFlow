using Linguaflow.DAL;
using LinguaFlow.Models;
using Microsoft.EntityFrameworkCore;

namespace LinguaFlow.BLL
{
    public class EnrollmentService
    {
        /// <summary>Share of the course price that goes to the tutor.</summary>
        public const decimal TutorFeeRate = 0.60m;

        private const string LegacyPendingStatus = "Pending Confirmation";

        private readonly EnrollmentRepository _enrollmentRepo;
        private readonly CourseRepository _courseRepo;
        private readonly TutorRepository _tutorRepo;
        private readonly LessonBookingService _booking;
        private readonly TimeProvider _clock;

        public EnrollmentService(
            EnrollmentRepository enrollmentRepo,
            CourseRepository courseRepo,
            TutorRepository tutorRepo,
            LessonBookingService booking,
            TimeProvider clock)
        {
            _clock = clock;
            _enrollmentRepo = enrollmentRepo;
            _courseRepo = courseRepo;
            _tutorRepo = tutorRepo;
            _booking = booking;
        }

        public List<Enrollment> GetAll()
        {
            return _enrollmentRepo.GetAll();
        }

        public List<Enrollment> GetByStudentId(int studentId)
        {
            return _enrollmentRepo.GetByStudentId(studentId);
        }

        public List<Enrollment> GetByTutorId(int tutorId)
        {
            return _enrollmentRepo.GetByTutorId(tutorId);
        }

        public Enrollment GetById(int id)
        {
            return _enrollmentRepo.GetById(id);
        }

        /// <summary>
        /// Enrolls a student in a course with a tutor, with the weekly lessons they picked from the tutor's
        /// schedule. Creates the pending payment and the tutor fee together with the enrollment.
        /// </summary>
        public EnrollResult Enroll(int studentId, int courseId, int tutorId, IEnumerable<LessonInput> lessons)
        {
            var picked = lessons.ToList();

            var course = _courseRepo.GetById(courseId);

            if (course == null)
            {
                return EnrollResult.Failure(EnrollmentError.CourseNotFound);
            }

            if (_tutorRepo.GetById(tutorId) == null)
            {
                return EnrollResult.Failure(EnrollmentError.TutorNotFound);
            }

            if (_enrollmentRepo.Exists(studentId, courseId, tutorId))
            {
                return EnrollResult.Failure(EnrollmentError.AlreadyEnrolled);
            }

            var now = _clock.GetUtcNow().UtcDateTime;
            Enrollment? enrollment = null;

            try
            {
                // Checking that the times are free and saving happen in one transaction.
                var lessonErrors = _enrollmentRepo.InSerializableTransaction(() =>
                {
                    var errors = _booking.Check(tutorId, picked, studentId);

                    if (errors.Count == 0)
                    {
                        enrollment = BuildEnrollment(studentId, course, tutorId, picked, now);
                        _enrollmentRepo.CreateEnrollment(enrollment);
                    }

                    return errors;
                });

                if (lessonErrors.Count > 0)
                {
                    return EnrollResult.InvalidLessons(lessonErrors);
                }
            }
            catch (DbUpdateException) when (_enrollmentRepo.Exists(studentId, courseId, tutorId))
            {
                // Two requests enrolled the same student at the same time; the database index stopped the second one.
                return EnrollResult.Failure(EnrollmentError.AlreadyEnrolled);
            }

            return EnrollResult.Success(enrollment!);
        }

        /// <summary>
        /// The enrollment with its first payment and the tutor fee. Classes start the week after the enrollment; the first
        /// payment covers the classes from the first one to the end of that calendar month.
        /// </summary>
        private static Enrollment BuildEnrollment(int studentId, Course course, int tutorId, List<LessonInput> lessons, DateTime now)
        {
            var enrolledOn = WinnipegTime.DateOf(new DateTimeOffset(now, TimeSpan.Zero));
            var period = BillingCalendar.FirstPeriod(enrolledOn, lessons);
            var subtotal = Math.Round(period.Hours * course.HourlyRate, 2, MidpointRounding.AwayFromZero);
            var price = PriceBreakdown.For(subtotal);

            return new Enrollment
            {
                StudentId = studentId,
                TutorId = tutorId,
                CourseId = course.Id,
                EnrollmentDate = now,
                FirstClassDate = period.FirstClassDate,
                Status = EnrollmentStatus.PendingConfirmation,
                Payment = new Payment
                {
                    Amount = price.Total,
                    Subtotal = price.Subtotal,
                    GstAmount = price.Gst,
                    RstAmount = price.Rst,
                    PeriodStart = period.FirstClassDate,
                    PeriodEnd = period.PeriodEnd,
                    Hours = period.Hours,
                    HourlyRate = course.HourlyRate,
                    Status = "Pending",
                    Method = "Pending",
                    CreatedAt = now
                },
                TutorFee = new TutorFee
                {
                    TutorId = tutorId,
                    FeeAmount = Math.Round(subtotal * TutorFeeRate, 2),
                    Status = "Pending",
                    CreatedAt = now
                },
                Lessons = lessons
                    .Select(l => new EnrollmentLesson { Day = l.Day, StartMinute = l.StartMinute, DurationMinutes = l.DurationMinutes })
                    .ToList()
            };
        }

        /// <summary>
        /// A student cancels one of their own enrollments that is still waiting for confirmation.
        /// Confirming is done by the admin when the payment is received, never by the student.
        /// </summary>
        public CancelOutcome CancelByStudent(int studentId, int enrollmentId)
        {
            var enrollment = _enrollmentRepo.GetById(enrollmentId);

            // An enrollment of another student looks the same as one that does not exist.
            if (enrollment == null || enrollment.StudentId != studentId)
            {
                return CancelOutcome.NotFound;
            }

            if (enrollment.Status != EnrollmentStatus.PendingConfirmation
                && enrollment.Status != LegacyPendingStatus)
            {
                return CancelOutcome.NotPending;
            }

            _enrollmentRepo.UpdateStatus(enrollmentId, EnrollmentStatus.Cancelled);

            return CancelOutcome.Updated;
        }

        public const int MaxReasonLength = 500;

        /// <summary>
        /// The admin sets a status by hand (an override). A reason is required and every change is logged
        /// with the admin's login and the time.
        /// </summary>
        public StatusChangeOutcome ChangeStatusByAdmin(int id, string status, string? reason, string adminEmail)
        {
            if (!EnrollmentStatus.IsValid(status))
            {
                return StatusChangeOutcome.InvalidStatus;
            }

            var trimmed = reason?.Trim();

            if (string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxReasonLength)
            {
                return StatusChangeOutcome.ReasonRequired;
            }

            var current = _enrollmentRepo.GetById(id);

            if (current == null)
            {
                return StatusChangeOutcome.NotFound;
            }

            if (current.Status == status)
            {
                return StatusChangeOutcome.Unchanged;
            }

            // Bringing back a cancelled enrollment: its times may have been taken in the meantime.
            var reactivating = current.Status == EnrollmentStatus.Cancelled && current.Lessons.Count > 0;

            if (reactivating)
            {
                var lessons = current.Lessons
                    .Select(l => new LessonInput(l.Day, l.StartMinute, l.DurationMinutes))
                    .ToList();

                return _enrollmentRepo.InSerializableTransaction(() =>
                {
                    if (_booking.Check(current.TutorId, lessons, current.StudentId, current.Id).Count > 0)
                    {
                        return StatusChangeOutcome.TimesTaken;
                    }

                    _enrollmentRepo.ChangeStatus(id, status, trimmed, adminEmail, DateTime.UtcNow);
                    return StatusChangeOutcome.Updated;
                });
            }

            _enrollmentRepo.ChangeStatus(id, status, trimmed, adminEmail, DateTime.UtcNow);

            return StatusChangeOutcome.Updated;
        }

        public bool IsEnrolled(int studentId, int courseId, int tutorId)
        {
            return _enrollmentRepo.Exists(studentId, courseId, tutorId);
        }

        public List<Enrollment> SearchByStudent(string studentSearch)
        {
            return _enrollmentRepo.SearchByStudent(studentSearch);
        }

        public List<Enrollment> SearchByTutor(string tutorSearch)
        {
            return _enrollmentRepo.SearchByTutor(tutorSearch);
        }
    }
}
