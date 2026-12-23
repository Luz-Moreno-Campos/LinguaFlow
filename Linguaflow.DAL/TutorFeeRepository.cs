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
                .Include(f => f.Enrollment).ThenInclude(e => e.Student)
                .Include(f => f.Enrollment).ThenInclude(e => e.Course)
                .Where(f => f.TutorId == tutorId)
                .OrderByDescending(f => f.CreatedAt)
                .ToList();
        }

        public decimal SumPendingFees()
        {
            return _context.TutorFees
                .Where(f => f.Status == "Pending")
                .Sum(f => f.FeeAmount);
        }
    }

}
