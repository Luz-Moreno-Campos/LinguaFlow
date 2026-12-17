using LinguaFlow.Models;
using Microsoft.EntityFrameworkCore;

namespace Linguaflow.DAL
{
    public class StudentRepository
    {
        private readonly LinguaFlowContext _context;

        public StudentRepository(LinguaFlowContext context)
        {
            _context = context;
        }


        public int CountStudents()
        {
            return _context.Students.Count();
        }

        public Student GetById(int id)
        {
            return _context.Students
                           .FirstOrDefault(s => s.Id == id);
        }

        /// <summary>A student with the enrollments, courses, tutors and languages needed by the detail pages.</summary>
        public Student? GetByIdWithDetails(int id)
        {
            return _context.Students
                .Include(s => s.Enrollments)
                    .ThenInclude(e => e.Course)
                .Include(s => s.Enrollments)
                    .ThenInclude(e => e.Tutor)
                        .ThenInclude(t => t.Language)
                .FirstOrDefault(s => s.Id == id);
        }

        public bool HasEnrollments(int id)
        {
            return _context.Enrollments.Any(e => e.StudentId == id);
        }

        public bool EmailExists(string email, int? excludeStudentId = null)
        {
            return _context.Students
                .Any(s => s.Email == email && s.Id != excludeStudentId);
        }

        public Student GetByEmail(string email)
        {
            return _context.Students.FirstOrDefault(s => s.Email == email);
        }



        public List<Student> GetAll(string searchName, int? languageId)
        {

            // Loads each student's enrollments with the course and the tutor (and the tutor's language),
            // because the language of a student comes from the tutors they study with.
            var query = _context.Students
                .Include(s => s.Enrollments)
                    .ThenInclude(e => e.Course)
                .Include(s => s.Enrollments)
                    .ThenInclude(e => e.Tutor)
                        .ThenInclude(t => t.Language)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(searchName))
            {
                query = query.Where(s =>
                    s.FirstName.Contains(searchName) ||
                    s.LastName.Contains(searchName));
            }

            if (languageId.HasValue)
            {
                query = query.Where(s =>
                    s.Enrollments.Any(e => e.Tutor.LanguageId == languageId.Value));
            }

            return query.OrderBy(s => s.Id).ToList();
        }

        
        public void Add(Student student)
        {
            _context.Students.Add(student);
            _context.SaveChanges();
        }

        
        public void Update(Student student)
        {
            _context.Students.Update(student);
            _context.SaveChanges();
        }

       
        public void Delete(int id)
        {
            var student = _context.Students.Find(id);
            if (student != null)
            {
                _context.Students.Remove(student);
                _context.SaveChanges();
            }
        }
    }
}
