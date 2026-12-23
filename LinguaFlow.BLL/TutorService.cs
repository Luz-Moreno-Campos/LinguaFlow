using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using LinguaFlow.Models;
using Linguaflow.DAL;

namespace LinguaFlow.BLL
{
    public class TutorService
    {
        private readonly TutorRepository _tutorRepo;

        public TutorService(TutorRepository tutorRepo)
        {
            _tutorRepo = tutorRepo;
        }

        
        public int CountTutors()
        {
            return _tutorRepo.CountTutors();
        }

        
        public List<Tutor> GetTutors(string searchName, int? languageId)
        {
            return _tutorRepo.GetAll(searchName, languageId);
        }

        public List<Tutor> GetTutorsByLanguage(int languageId)
        {
            return _tutorRepo.GetTutorsByLanguage(languageId);
        }

        public Tutor GetById(int id)
        {
            return _tutorRepo.GetById(id);
        }

        public Tutor? GetByEmail(string email)
        {
            return _tutorRepo.GetByEmail(email);
        }

        public void CreateTutor(Tutor tutor)
        {
            ThrowIfEmailTaken(tutor);
            _tutorRepo.Add(tutor);
        }

        public void UpdateTutor(Tutor tutor)
        {
            ThrowIfEmailTaken(tutor);
            _tutorRepo.Update(tutor);
        }

        private void ThrowIfEmailTaken(Tutor tutor)
        {
            if (!string.IsNullOrWhiteSpace(tutor.Email)
                && _tutorRepo.EmailExists(tutor.Email, tutor.Id == 0 ? null : tutor.Id))
            {
                throw new InvalidOperationException($"A tutor with email {tutor.Email} already exists.");
            }
        }

    
        public void DeleteTutor(int id)
        {
            if (_tutorRepo.HasEnrollments(id))
            {
                throw new InvalidOperationException(
                    "This tutor cannot be deleted because they have enrollments.");
            }

            _tutorRepo.Delete(id);
        }
    }
}


