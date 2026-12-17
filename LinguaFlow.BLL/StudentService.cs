using Linguaflow.DAL;
using LinguaFlow.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace LinguaFlow.BLL
{
    public class StudentService
    {
        private readonly StudentRepository _studentRepo;

        public StudentService(StudentRepository studentRepo)
        {
            _studentRepo = studentRepo;
        }

        public int CountStudents()
        {
            return _studentRepo.CountStudents();
        }

        public Student GetStudentById(int id)
        {
            return _studentRepo.GetById(id);
        }

        public List<Student> GetStudents(string searchName, int? languageId)
        {
            return _studentRepo.GetAll(searchName, languageId);
        }

        public Student GetByEmail(string email)
        {
            return _studentRepo.GetByEmail(email);
        }


        public Student? GetStudentWithDetails(int id)
        {
            return _studentRepo.GetByIdWithDetails(id);
        }

        public void CreateStudent(Student student)
        {
            if (_studentRepo.EmailExists(student.Email))
            {
                throw new InvalidOperationException($"A student with email {student.Email} already exists.");
            }

            _studentRepo.Add(student);
        }

        public void UpdateStudent(Student student)
        {
            if (_studentRepo.EmailExists(student.Email, student.Id))
            {
                throw new InvalidOperationException($"A student with email {student.Email} already exists.");
            }

            _studentRepo.Update(student);
        }

        public void DeleteStudent(int id)
        {
            if (_studentRepo.HasEnrollments(id))
            {
                throw new InvalidOperationException(
                    "This student cannot be deleted because they have enrollments.");
            }

            _studentRepo.Delete(id);
        }
    }
}

