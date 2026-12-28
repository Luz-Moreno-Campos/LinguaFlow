using LinguaFlow.Models;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Linguaflow.DAL
{
    public class TutorFeeRepository
    {
        private readonly LinguaFlowContext _context;

        public TutorFeeRepository(LinguaFlowContext context)
        {
            _context = context;
        }

        public List<TutorFee> GetByTutorId(int tutorId)
        {
            return _context.TutorFees
                .Include(f => f.Payment)
                .Include(f => f.Enrollment).ThenInclude(e => e.Student)
                .Include(f => f.Enrollment).ThenInclude(e => e.Course)
                .Where(f => f.TutorId == tutorId)
                .OrderByDescending(f => f.CreatedAt)
                .ToList();
        }

        public List<TutorFee> GetAll()
        {
            return _context.TutorFees
                .Include(f => f.Tutor)
                .Include(f => f.Payment)
                .Include(f => f.Enrollment).ThenInclude(e => e.Student)
                .Include(f => f.Enrollment).ThenInclude(e => e.Course)
                .OrderBy(f => f.Status == "Pending" ? 0 : 1)
                .ThenByDescending(f => f.CreatedAt)
                .ToList();
        }

        public TutorFee? GetById(int id)
        {
            return _context.TutorFees.Find(id);
        }

        public void Save()
        {
            _context.SaveChanges();
        }

        public decimal SumPendingFees()
        {
            return _context.TutorFees
                .Where(f => f.Status == "Pending")
                .Sum(f => f.FeeAmount);
        }
    }

}
