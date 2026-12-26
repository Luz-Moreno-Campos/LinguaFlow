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

        public EnrollmentService(
            EnrollmentRepository enrollmentRepo,
            CourseRepository courseRepo,
            TutorRepository tutorRepo)
        {
            _enrollmentRepo = enrollmentRepo;
            _courseRepo = courseRepo;
            _tutorRepo = tutorRepo;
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
        /// Enrolls a student in a course with a tutor. Creates the pending payment and the
        /// tutor fee together with the enrollment.
        /// </summary>
        public EnrollResult Enroll(int studentId, int courseId, int tutorId)
        {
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

            var now = DateTime.UtcNow;
            var price = PriceBreakdown.For(course.Price);

            var enrollment = new Enrollment
            {
                StudentId = studentId,
                TutorId = tutorId,
                CourseId = courseId,
                EnrollmentDate = now,
                Status = EnrollmentStatus.PendingConfirmation,
                Payment = new Payment
                {
                    Amount = price.Total,
                    Subtotal = price.Subtotal,
                    GstAmount = price.Gst,
                    RstAmount = price.Rst,
                    Status = "Pending",
                    Method = "Pending",
                    CreatedAt = now
                },
                TutorFee = new TutorFee
                {
                    TutorId = tutorId,
                    FeeAmount = Math.Round(course.Price * TutorFeeRate, 2),
                    Status = "Pending",
                    CreatedAt = now
                }
            };

            try
            {
                _enrollmentRepo.CreateEnrollment(enrollment);
            }
            catch (DbUpdateException) when (_enrollmentRepo.Exists(studentId, courseId, tutorId))
            {
                // Two requests enrolled the same student at the same time; the database index stopped the second one.
                return EnrollResult.Failure(EnrollmentError.AlreadyEnrolled);
            }

            return EnrollResult.Success(enrollment);
        }

        /// <summary>
        /// A student confirms or cancels one of their own enrollments that is waiting for an answer.
        /// </summary>
        public RespondOutcome RespondToEnrollment(int studentId, int enrollmentId, bool accept)
        {
            var enrollment = _enrollmentRepo.GetById(enrollmentId);

            // An enrollment of another student looks the same as one that does not exist.
            if (enrollment == null || enrollment.StudentId != studentId)
            {
                return RespondOutcome.NotFound;
            }

            if (enrollment.Status != EnrollmentStatus.PendingConfirmation
                && enrollment.Status != LegacyPendingStatus)
            {
                return RespondOutcome.NotPending;
            }

            // The student can always cancel, but can only confirm once the admin has received the payment.
            if (accept && enrollment.Payment?.Status != PaymentStatus.Paid)
            {
                return RespondOutcome.PaymentRequired;
            }

            _enrollmentRepo.UpdateStatus(
                enrollmentId,
                accept ? EnrollmentStatus.Confirmed : EnrollmentStatus.Cancelled);

            return RespondOutcome.Updated;
        }

        /// <summary>Sets any valid status (used by the admin). Returns false if the status is invalid or the enrollment does not exist.</summary>
        public bool UpdateStatus(int id, string status)
        {
            if (!EnrollmentStatus.IsValid(status))
            {
                return false;
            }

            return _enrollmentRepo.UpdateStatus(id, status);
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
