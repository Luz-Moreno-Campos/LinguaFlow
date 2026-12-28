using System.Data;
using LinguaFlow.Models;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Linguaflow.DAL
{
    public class EnrollmentRepository
    {
        private readonly LinguaFlowContext _context;

        public EnrollmentRepository(LinguaFlowContext context)
        {
            _context = context;
        }

        public int CountEnrollments()
        {
            return _context.Enrollments.Count();
        }


        public List<Enrollment> GetAll()
        {
            return _context.Enrollments
                .Include(e => e.Student)
                .Include(e => e.Course)
                .Include(e => e.Tutor)
                .OrderBy(e => e.Id)
                .ToList();
        }

        public List<Enrollment> GetByStudentId(int studentId)
        {
            return _context.Enrollments
                .Include(e => e.Student)
                .Include(e => e.Course)
                .Include(e => e.Tutor)
                .Include(e => e.Payments)
                .Include(e => e.Lessons)
                .Where(e => e.StudentId == studentId)
                .ToList();
        }


        /// <summary>The enrollments that are billed every month: confirmed or active ones, with their lessons and payments.</summary>
        public List<Enrollment> GetBillable()
        {
            return _context.Enrollments
                .Include(e => e.Course)
                .Include(e => e.Student)
                .Include(e => e.Lessons)
                .Include(e => e.Payments)
                .Where(e => e.Status == EnrollmentStatus.Confirmed || e.Status == EnrollmentStatus.Active)
                .OrderBy(e => e.Id)
                .ToList();
        }

        public List<Enrollment> GetByTutorId(int tutorId)
        {
            return _context.Enrollments
                .Include(e => e.Student)
                .Include(e => e.Course)
                .Include(e => e.Tutor)
                .Include(e => e.Lessons)
                .Where(e => e.TutorId == tutorId)
                .OrderByDescending(e => e.EnrollmentDate)
                .ToList();
        }

        public void CreateEnrollment(Enrollment enrollment)
        {
            _context.Enrollments.Add(enrollment);
            _context.SaveChanges();
        }


        /// <summary>
        /// The weekly lessons of a tutor that are taken: every lesson of an enrollment that is not cancelled
        /// (leaving out one enrollment, when it is the one being checked).
        /// </summary>
        public List<EnrollmentLesson> GetBookedLessons(int tutorId, int? exceptEnrollmentId = null)
        {
            return _context.EnrollmentLessons
                .AsNoTracking()
                .Where(l => l.Enrollment.TutorId == tutorId
                            && l.Enrollment.Status != EnrollmentStatus.Cancelled
                            && l.EnrollmentId != exceptEnrollmentId)
                .ToList();
        }

        /// <summary>The weekly lessons a student already has with any tutor (cancelled enrollments do not count).</summary>
        public List<EnrollmentLesson> GetStudentLessons(int studentId, int? exceptEnrollmentId = null)
        {
            return _context.EnrollmentLessons
                .AsNoTracking()
                .Where(l => l.Enrollment.StudentId == studentId
                            && l.Enrollment.Status != EnrollmentStatus.Cancelled
                            && l.EnrollmentId != exceptEnrollmentId)
                .ToList();
        }

        /// <summary>
        /// Runs the work (checking that the times are free and saving the enrollment) as one serializable transaction,
        /// so two students booking the same time at the same moment cannot both succeed.
        /// </summary>
        public T InSerializableTransaction<T>(Func<T> work)
        {
            using var transaction = _context.Database.BeginTransaction(IsolationLevel.Serializable);
            var result = work();
            transaction.Commit();
            return result;
        }

        public Enrollment GetById(int id)
        {
            return WithDetails().FirstOrDefault(e => e.Id == id);
        }

        /// <summary>The enrollment that a payment belongs to, with everything an email needs.</summary>
        public Enrollment? GetByPaymentId(int paymentId)
        {
            return WithDetails().FirstOrDefault(e => e.Payments.Any(p => p.Id == paymentId));
        }

        private IQueryable<Enrollment> WithDetails()
        {
            return _context.Enrollments
                .Include(e => e.Student)
                .Include(e => e.Tutor)
                .Include(e => e.Course)
                .Include(e => e.Payments)
                .Include(e => e.TutorFees)
                .Include(e => e.StatusChanges)
                .Include(e => e.Lessons);
        }


        public bool UpdateStatus(int id, string status)
        {
            var enrollment = _context.Enrollments.Find(id);

            if (enrollment == null)
            {
                return false;
            }

            enrollment.Status = status;
            _context.SaveChanges();

            return true;
        }

        /// <summary>Changes the status and writes the log entry in one save, so one never exists without the other.</summary>
        public bool ChangeStatus(int id, string newStatus, string reason, string changedBy, DateTime now)
        {
            var enrollment = _context.Enrollments.Find(id);

            if (enrollment == null)
            {
                return false;
            }

            _context.EnrollmentStatusChanges.Add(new EnrollmentStatusChange
            {
                EnrollmentId = id,
                FromStatus = enrollment.Status,
                ToStatus = newStatus,
                Reason = reason,
                ChangedBy = changedBy,
                ChangedAt = now
            });

            enrollment.Status = newStatus;
            _context.SaveChanges();

            return true;
        }

        public bool Exists(int studentId, int courseId, int tutorId)
        {
            return _context.Enrollments
                .Any(e => e.StudentId == studentId
                       && e.CourseId == courseId
                       && e.TutorId == tutorId
                       && e.Status != "Cancelled");
        }


      
        public List<Enrollment> SearchByStudent(string studentSearch)
        {
            if (string.IsNullOrWhiteSpace(studentSearch))
                return GetAll(); 

            return _context.Enrollments
                .Include(e => e.Student)
                .Include(e => e.Course)
                .Include(e => e.Tutor)
                .Where(e => e.Student != null &&
                           (e.Student.FirstName.Contains(studentSearch) ||
                            e.Student.LastName.Contains(studentSearch)))
                .ToList();
        }

       
        public List<Enrollment> SearchByTutor(string tutorSearch)
        {
            if (string.IsNullOrWhiteSpace(tutorSearch))
                return GetAll();

            return _context.Enrollments
                .Include(e => e.Student)
                .Include(e => e.Course)
                .Include(e => e.Tutor)
                .Where(e => e.Tutor != null &&
                           (e.Tutor.FirstName.Contains(tutorSearch) ||
                            e.Tutor.LastName.Contains(tutorSearch)))
                .ToList();
        }

    }
}
