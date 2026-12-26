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
                .Include(e => e.Payment)
                .Where(e => e.StudentId == studentId)
                .ToList();
        }


        public List<Enrollment> GetByTutorId(int tutorId)
        {
            return _context.Enrollments
                .Include(e => e.Student)
                .Include(e => e.Course)
                .Include(e => e.Tutor)
                .Where(e => e.TutorId == tutorId)
                .OrderByDescending(e => e.EnrollmentDate)
                .ToList();
        }

        public void CreateEnrollment(Enrollment enrollment)
        {
            _context.Enrollments.Add(enrollment);
            _context.SaveChanges();
        }


        public Enrollment GetById(int id)
        {
            return _context.Enrollments
                .Include(e => e.Student)
                .Include(e => e.Tutor)
                .Include(e => e.Course)
                .Include(e => e.Payment)
                .Include(e => e.TutorFee) 
                .FirstOrDefault(e => e.Id == id);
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
